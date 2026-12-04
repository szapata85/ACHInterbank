using System.Data.Common;
using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;
using System.Text.RegularExpressions;

internal sealed class LocalRedeploy(
    string root,
    Dictionary<string, string> environment,
    string database,
    int sqlPort)
{
    private const string Project = "achinterbank";
    private const string Volume = "achinterbank_ach_sqlserver_data";
    private const string SqlImage = "mcr.microsoft.com/mssql/server:2025-latest";
    private const string SqlClient =
        """export SQLCMDPASSWORD="$MSSQL_SA_PASSWORD"; exec /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b -h -1 -W -i /dev/stdin -d "$1" """;
    private const string MigrationHistory =
        "SET NOCOUNT ON; IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NOT NULL " +
        "SELECT MigrationId FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;";
    private static readonly string[] Services = ["sqlserver", "achinterbank-api", "achinterbank-spa"];
    private static readonly string[] ComposeArgs = ["compose", "-p", Project, "-f", "docker-compose.yml"];
    private static readonly HashSet<string> RootBuildFiles =
        [".dockerignore", "global.json", "Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props"];

    public static void Execute(string root, Dictionary<string, string> environment, string database, int sqlPort)
        => new LocalRedeploy(root, environment, database, sqlPort).Run();

    private void Run()
    {
        string endpoint = Environment.GetEnvironmentVariable("DOCKER_HOST") ??
            DockerRead("context", "inspect", "--format", "{{.Endpoints.docker.Host}}").Trim();
        if (!endpoint.StartsWith("npipe://", StringComparison.OrdinalIgnoreCase) &&
            !endpoint.StartsWith("unix://", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("El redespliegue requiere un motor Docker local (socket Unix o named pipe).");

        environment["DATABASE_APPLY_MIGRATIONS"] = "true";
        environment["DATABASE_APPLY_SEED"] = "true";
        Compose("config", "--quiet");
        string[] oldIds = Lines(DockerRead("ps", "-aq", "--filter", $"label=com.docker.compose.project={Project}"));
        if (oldIds.Length == 0)
            throw new InvalidOperationException("No hay un stack activo para respaldar. Para una instalación nueva use 'up'.");

        using JsonDocument inspection = JsonDocument.Parse(DockerRead(["inspect", .. oldIds]));
        JsonElement[] containers = inspection.RootElement.EnumerateArray().ToArray();
        foreach (JsonElement container in containers)
        {
            JsonElement labels = container.GetProperty("Config").GetProperty("Labels");
            string workingDir = labels.GetProperty("com.docker.compose.project.working_dir").GetString()!;
            if (!Path.TrimEndingDirectorySeparator(Path.GetFullPath(workingDir))
                .Equals(Path.TrimEndingDirectorySeparator(root), OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                throw new InvalidOperationException("Otro directorio utiliza el mismo nombre de proyecto Docker.");
        }
        JsonElement sql = FindService(containers, "sqlserver");
        JsonElement api = FindService(containers, "achinterbank-api");
        if (!HasEnv(sql, "MSSQL_PID=Developer") || !HasEnv(api, "ASPNETCORE_ENVIRONMENT=Development"))
            throw new InvalidOperationException("El stack activo no corresponde a SQL Server Developer y API Development.");
        if (!api.GetProperty("Mounts").EnumerateArray().Any(mount =>
            mount.GetProperty("Destination").GetString() == "/app/appsettings.json" &&
            mount.GetProperty("Type").GetString() == "bind" && !mount.GetProperty("RW").GetBoolean()))
            throw new InvalidOperationException("La API local debe montar appsettings.json en solo lectura.");
        VerifyVolume(sql);
        string sqlId = sql.GetProperty("Id").GetString()!;
        if (!DockerRead("port", sqlId, "1433/tcp").Trim().Equals($"127.0.0.1:{sqlPort}", StringComparison.Ordinal))
            throw new InvalidOperationException("El puerto SQL local configurado difiere del contenedor activo.");
        if (!HasEnv(sql, $"MSSQL_SA_PASSWORD={environment["MSSQL_SA_PASSWORD"]}"))
            throw new InvalidOperationException("La credencial SQL configurada difiere de la del contenedor activo.");
        const string sqlConnectionKey = "ConnectionStrings__SqlConnection=";
        string? activeConnection = api.GetProperty("Config").GetProperty("Env").EnumerateArray()
            .Select(item => item.GetString())
            .FirstOrDefault(value => value?.StartsWith(sqlConnectionKey, StringComparison.OrdinalIgnoreCase) == true);
        var connection = new DbConnectionStringBuilder
        {
            ConnectionString = activeConnection?[sqlConnectionKey.Length..] ?? ""
        };
        if (!(connection.TryGetValue("Database", out object? activeDatabase) ||
              connection.TryGetValue("Initial Catalog", out activeDatabase)) ||
            !string.Equals(Convert.ToString(activeDatabase), database, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("El catálogo SQL configurado difiere del de la API activa.");

        string revision = GitRead("rev-parse", "HEAD").Trim();
        string stamp = $"{DateTime.UtcNow:yyyyMMddTHHmmssZ}-{Guid.NewGuid():N}"[..29];
        string userData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.DoNotVerify);
        if (!Path.IsPathFullyQualified(userData))
            throw new InvalidOperationException("No se encontró el directorio privado de datos del usuario.");
        string backupDir = CreatePrivateDirectory(Path.Combine(userData, "ACHInterbank-backups", stamp));
        Console.WriteLine($"Directorio protegido: {backupDir}");

        bool existingDatabase = DatabaseExists(sqlId);
        string previousMigrations = "";
        if (existingDatabase)
        {
            Backup(sqlId, backupDir, stamp);
            previousMigrations = Sql(sqlId, database, MigrationHistory);
        }
        else
        {
            Console.WriteLine($"SQL Server no contiene {database}. EF Core la creará al arrancar la API.");
        }
        File.WriteAllText(Path.Combine(backupDir, "migrations-before.txt"), previousMigrations);
        SaveRollbackImages(containers, backupDir, stamp);
        Compose("ps", "-a");

        string stage = CreatePrivateDirectory(Path.Combine(Path.GetTempPath(), "achinterbank-build-" + Guid.NewGuid().ToString("N")));
        try
        {
            StageSources(stage);
            Docker("buildx", "build", "--no-cache", "--pull", "--load",
                "--label", $"org.opencontainers.image.revision={revision}", "-t", "achinterbank-api:local",
                "-f", Path.Combine(stage, "src", "Cfa.ACHInterbank.Api", "Dockerfile"), stage);
            Docker("buildx", "build", "--no-cache", "--pull", "--load",
                "--label", $"org.opencontainers.image.revision={revision}", "-t", "achinterbank-spa:local",
                Path.Combine(stage, "web", "ach-interbank-ui"));
        }
        finally
        {
            Directory.Delete(stage, recursive: true);
        }

        if (DockerRead("image", "inspect", "--format", "{{.Id}}", SqlImage).Trim() != sql.GetProperty("Image").GetString())
            throw new InvalidOperationException("La etiqueta SQL Server apunta a una imagen distinta de la activa.");

        Directory.CreateDirectory(Path.Combine(root, ".runtime", "logs"));
        Directory.CreateDirectory(Path.Combine(root, ".runtime", "cenit"));
        Compose("down", "--remove-orphans");
        if (Lines(DockerRead("ps", "-aq", "--filter", $"label=com.docker.compose.project={Project}")).Length != 0)
            throw new InvalidOperationException("Todavía existen contenedores del proyecto anterior.");
        Docker("volume", "inspect", "--format", "{{.Name}}", Volume);

        Compose("up", "-d", "--wait", "--wait-timeout", "420", "--no-build", "--pull", "never", "sqlserver");
        string currentSql = ComposeRead("ps", "-q", "sqlserver").Trim();
        using JsonDocument currentSqlInfo = JsonDocument.Parse(DockerRead("inspect", currentSql));
        VerifyVolume(currentSqlInfo.RootElement[0]);
        if (existingDatabase && !DatabaseExists(currentSql))
            throw new InvalidOperationException("La base respaldada no aparece en el SQL Server recreado.");
        Sql(currentSql, "master", "SET NOCOUNT ON; SELECT 1;");

        // A single API instance applies EF migrations and runs the registered seeders before readiness.
        Compose("up", "-d", "--wait", "--wait-timeout", "720", "--no-deps", "--no-build", "--pull", "never", "achinterbank-api");
        string currentMigrations = Sql(currentSql, database, MigrationHistory);
        var applied = Lines(currentMigrations).ToHashSet(StringComparer.Ordinal);
        string migrationsPath = Path.Combine(root, "src", "Cfa.ACHInterbank.Persistence.Migrations.SqlServer", "DataBase", "Migrations", "SqlServer");
        string[] expected = Directory.EnumerateFiles(migrationsPath, "*.cs")
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Where(name => Regex.IsMatch(name, @"^\d{14}_[^.]+$"))
            .ToArray();
        if (expected.Length == 0 || expected.Except(applied).Any() || Lines(previousMigrations).Except(applied).Any())
            throw new InvalidOperationException("El historial EF contiene migraciones pendientes o perdió entradas previas.");
        File.WriteAllText(Path.Combine(backupDir, "migrations-after.txt"), currentMigrations);
        string[] newlyApplied = applied.Except(Lines(previousMigrations)).Order().ToArray();
        Console.WriteLine($"EF SQL Server: {expected.Length} migraciones del código presentes, {newlyApplied.Length} aplicadas durante el redespliegue.");
        foreach (string migration in newlyApplied)
            Console.WriteLine($"Migración aplicada: {migration}");

        Sql(currentSql, database, $"DBCC CHECKDB ([{database}]) WITH NO_INFOMSGS;");
        if (Lines(Sql(currentSql, database, "SET NOCOUNT ON; DBCC CHECKCONSTRAINTS WITH ALL_CONSTRAINTS, NO_INFOMSGS;")).Length != 0)
            throw new InvalidOperationException("SQL Server reportó incumplimientos de restricciones.");
        Compose("up", "-d", "--wait", "--wait-timeout", "240", "--no-deps", "--no-build", "--pull", "never", "achinterbank-spa");
        string currentSpa = ComposeRead("ps", "-q", "achinterbank-spa").Trim();
        Docker("exec", currentSpa, "curl", "-fsS", "-o", "/dev/null", "http://achinterbank-api:8080/health/ready");
        Docker("exec", currentSpa, "curl", "-fsS", "-o", "/dev/null", "http://localhost/");
        Compose("ps", "-a");
        Compose("images");
        string[] currentIds = Lines(ComposeRead("ps", "-q"));
        using JsonDocument deployed = JsonDocument.Parse(DockerRead(["inspect", .. currentIds]));
        foreach (JsonElement service in deployed.RootElement.EnumerateArray())
        {
            JsonElement state = service.GetProperty("State");
            if (service.GetProperty("RestartCount").GetInt32() != 0 ||
                state.GetProperty("Health").GetProperty("Status").GetString() != "healthy")
                throw new InvalidOperationException("Un contenedor nuevo se reinició o perdió el estado saludable.");
        }
        Console.WriteLine($"Redespliegue local completado. Revisión base: {revision}. Evidencias: {backupDir}");
    }

    private void Backup(string sqlId, string backupDir, string stamp)
    {
        string remote = $"/tmp/achinterbank-{stamp}.bak";
        string local = Path.Combine(backupDir, $"{database}.bak");
        Sql(sqlId, "master", $"""
            BACKUP DATABASE [{database}] TO DISK=N'{remote}' WITH COPY_ONLY, CHECKSUM, COMPRESSION;
            RESTORE VERIFYONLY FROM DISK=N'{remote}' WITH CHECKSUM;
            """);
        Docker("cp", $"{sqlId}:{remote}", local);
        string remoteHash = DockerRead("exec", sqlId, "sha256sum", remote).Split(' ')[0];
        using var file = File.OpenRead(local);
        string localHash = Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
        if (!string.Equals(remoteHash, localHash, StringComparison.Ordinal))
            throw new InvalidOperationException("La copia del respaldo no coincide con el archivo verificado por SQL Server.");
        File.WriteAllText(Path.Combine(backupDir, "sha256.txt"), $"{localHash}  {Path.GetFileName(local)}{Environment.NewLine}");
        Docker("exec", sqlId, "rm", "--", remote);
        Console.WriteLine($"Respaldo SQL verificado y copiado ({file.Length} bytes).");
    }

    private void SaveRollbackImages(JsonElement[] containers, string backupDir, string stamp)
    {
        var lines = new List<string> { "services:" };
        foreach (string service in Services)
        {
            string tag = $"achinterbank-rollback/{service}:{stamp}";
            string image = FindService(containers, service).GetProperty("Image").GetString()!;
            Docker("image", "tag", image, tag);
            lines.Add($"  {service}:");
            lines.Add($"    image: {tag}");
        }
        File.WriteAllLines(Path.Combine(backupDir, "rollback.compose.yml"), lines);
    }

    private void StageSources(string stage)
    {
        string sourceList = GitRead("-c", "core.quotepath=false", "ls-files", "-z", "--cached", "--others", "--exclude-standard");
        foreach (string relative in sourceList.Split('\0', StringSplitOptions.RemoveEmptyEntries).Distinct())
        {
            if (!relative.StartsWith("src/", StringComparison.Ordinal) &&
                !relative.StartsWith("web/ach-interbank-ui/", StringComparison.Ordinal) &&
                !relative.StartsWith("artifacts/sql/quartz/", StringComparison.Ordinal) &&
                !RootBuildFiles.Contains(relative))
                continue;
            if (Regex.IsMatch(relative,
                @"(^|/)(appsettings[^/]*\.json|\.env[^/]*|\.npmrc|secrets[^/]*|[^/]+\.(pfx|pem|key)|bin|obj|dist|node_modules|\.git)(/|$)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                continue;

            string input = Path.Combine(root, relative);
            if (!File.Exists(input))
                continue;
            if (File.GetAttributes(input).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidOperationException($"El contexto contiene un enlace de archivo: {relative}.");
            string output = Path.Combine(stage, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            File.Copy(input, output);
        }
        // docker-compose.yml mounts the real configuration at runtime.
        File.WriteAllText(Path.Combine(stage, "src", "Cfa.ACHInterbank.Api", "appsettings.json"), "{}");
    }

    private static string CreatePrivateDirectory(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            return path;
        }
        SecurityIdentifier user = WindowsIdentity.GetCurrent().User!;
        DirectorySecurity acl = new();
        acl.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        acl.AddAccessRule(new FileSystemAccessRule(user, FileSystemRights.FullControl,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(path).Create(acl);
        return path;
    }

    private static JsonElement FindService(JsonElement[] containers, string service)
        => containers.Single(container =>
        {
            JsonElement labels = container.GetProperty("Config").GetProperty("Labels");
            return labels.GetProperty("com.docker.compose.service").GetString() == service &&
                (!labels.TryGetProperty("com.docker.compose.oneoff", out JsonElement oneOff) ||
                 !string.Equals(oneOff.GetString(), "true", StringComparison.OrdinalIgnoreCase));
        });

    private static bool HasEnv(JsonElement container, string value)
        => container.GetProperty("Config").GetProperty("Env").EnumerateArray().Any(item => item.GetString() == value);

    private static void VerifyVolume(JsonElement sql)
    {
        if (!sql.GetProperty("Mounts").EnumerateArray().Any(mount =>
            mount.GetProperty("Destination").GetString() == "/var/opt/mssql" &&
            mount.GetProperty("Type").GetString() == "volume" &&
            mount.GetProperty("Name").GetString() == Volume))
            throw new InvalidOperationException("SQL Server no está enlazado al volumen persistente esperado.");
    }

    private static string[] Lines(string value)
        => value.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private string Sql(string id, string db, string query)
        => ProcessCommand("docker", ["exec", "-i", id, "sh", "-c", SqlClient, "sqlcmd", db], capture: true, query);

    private bool DatabaseExists(string id)
        => Sql(id, "master",
            $"SET NOCOUNT ON; SELECT CASE WHEN DB_ID(N'{database}') IS NULL THEN 0 ELSE 1 END;").Trim() switch
        {
            "1" => true,
            "0" => false,
            _ => throw new InvalidOperationException("SQL Server no confirmó la existencia de la base.")
        };

    private string GitRead(params string[] args) => ProcessCommand("git", args, capture: true);
    private string DockerRead(params string[] args) => ProcessCommand("docker", args, capture: true);
    private void Docker(params string[] args) => ProcessCommand("docker", args, capture: false);
    private string ComposeRead(params string[] args) => DockerRead([.. ComposeArgs, .. args]);
    private void Compose(params string[] args) => Docker([.. ComposeArgs, .. args]);

    private string ProcessCommand(string executable, string[] args, bool capture, string? input = null)
    {
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = root,
            UseShellExecute = false,
            RedirectStandardInput = input is not null,
            RedirectStandardOutput = capture,
            RedirectStandardError = capture
        };
        foreach (string arg in args)
            start.ArgumentList.Add(arg);
        if (executable == "docker" && args[0] == "compose")
        {
            foreach ((string key, string value) in environment)
                start.Environment[key] = value;
        }
        using Process process = Process.Start(start)
            ?? throw new InvalidOperationException($"No se pudo iniciar {executable}.");
        Task<string> output = capture ? process.StandardOutput.ReadToEndAsync() : Task.FromResult("");
        Task<string> errors = capture ? process.StandardError.ReadToEndAsync() : Task.FromResult("");
        if (input is not null)
        {
            process.StandardInput.WriteLine(input);
            process.StandardInput.Close();
        }
        process.WaitForExit();
        errors.GetAwaiter().GetResult();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"{executable} {args[0]} falló (código {process.ExitCode}).");
        return output.GetAwaiter().GetResult();
    }
}
