using Cfa.ACHInterbank.Domain.Entities.Transactions.Enums;
using System.Globalization;
using Cfa.ACHInterbank.Application.ACH.Interfaces;
using Cfa.ACHInterbank.Application.ACH.Interfaces.Repositories;
using Cfa.ACHInterbank.Application.ACH.Models;
using Cfa.ACHInterbank.Application.DataBase;
using Cfa.ACHInterbank.Domain.Models.Configurations;

namespace Cfa.ACHInterbank.Application.ACH.Services;

[Scoped]
public class CatalogTypesService : ICatalogTypesService
{
    private readonly ICatalogTypesRepository _repository;
    private readonly IUnitOfWork _unitOfWork;

    public CatalogTypesService(ICatalogTypesRepository repository, IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<CatalogTypeItemDto>> GetAllAsync(string catalogType, CancellationToken ct = default)
    {
        var type = ParseCatalogType(catalogType);
        if (type is null)
        {
            throw new ArgumentException("Tipo de catálogo inválido.");
        }

        return await _repository.ListAsync(type.Value, ct);
    }

    public async Task<CatalogTypeItemDto> CreateAsync(string catalogType, CatalogTypeUpsertRequest request, CancellationToken ct = default)
    {
        var type = ParseCatalogType(catalogType) ?? throw new ArgumentException("Tipo de catálogo inválido.");

        var validationError = ValidateRequest(request);
        if (!string.IsNullOrEmpty(validationError))
        {
            throw new ArgumentException(validationError);
        }

        var code = request.Code!.Trim().ToUpperInvariant();
        ValidateOperationalCatalogCode(type, code);
        if (await _repository.ExistsAsync(type, code, ct))
        {
            throw new CatalogConflictException("Ya existe un registro con ese código.");
        }

        ValidateOperationalCatalog(type, code, request);
        if (IsOperational(type) && request.IsActive == false) throw new ArgumentException("La creación debe ser activa. Utiliza la baja lógica para desactivar.");
        await _repository.AddAsync(type, code, request.Name!.Trim(), request.Description?.Trim(), ct);
        // New rows use the canonical active state. An existing inactive code is reactivated with PUT.
        await CommitAsync(ct);

        return new CatalogTypeItemDto { Code = code, Name = request.Name!.Trim(), Description = request.Description?.Trim(), IsActive = IsOperational(type) ? true : null };
    }

    public Task<CatalogTypeItemDto> UpdateAsync(string catalogType, string code, CatalogTypeUpsertRequest request, CancellationToken ct = default)
        => ParseCatalogType(catalogType) is CatalogTypeKey.AccountTypes or CatalogTypeKey.TransactionTypes
            ? _unitOfWork.ExecuteInTransactionAsync(() => UpdateCoreAsync(catalogType, code, request, ct), ct)
            : UpdateCoreAsync(catalogType, code, request, ct);

    private async Task<CatalogTypeItemDto> UpdateCoreAsync(string catalogType, string code, CatalogTypeUpsertRequest request, CancellationToken ct)
    {
        var type = ParseCatalogType(catalogType) ?? throw new ArgumentException("Tipo de catálogo inválido.");

        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("El código es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new ArgumentException("El nombre es obligatorio.");
        }

        var normalizedCode = code.Trim().ToUpperInvariant();
        ValidateOperationalCatalog(type, normalizedCode, request);
        if ((type is CatalogTypeKey.TransactionTypes or CatalogTypeKey.AccountTypes)
            && request.Code is not null && request.Code.Trim() != normalizedCode)
            throw new ArgumentException("No se puede cambiar el código de un tipo operativo.");
        if (IsOperational(type) && request.IsActive.HasValue
            && !await _repository.SetOperationalStatusAsync(type, normalizedCode, request.IsActive.Value, ct))
            throw new KeyNotFoundException("Registro no encontrado.");
        var updated = await _repository.UpdateAsync(type, normalizedCode, request.Name.Trim(), request.Description?.Trim(), ct);
        if (!updated)
        {
            throw new KeyNotFoundException("Registro no encontrado.");
        }

        await CommitAsync(ct);
        return (await _repository.ListAsync(type, ct)).Single(x => x.Code == normalizedCode);
    }

    public async Task DeleteAsync(string catalogType, string code, CancellationToken ct = default)
    {
        if (ParseCatalogType(catalogType) is CatalogTypeKey.AccountTypes or CatalogTypeKey.TransactionTypes)
            await _unitOfWork.ExecuteInTransactionAsync(async () => { await DeleteCoreAsync(catalogType, code, ct); return true; }, ct);
        else await DeleteCoreAsync(catalogType, code, ct);
    }

    private async Task DeleteCoreAsync(string catalogType, string code, CancellationToken ct)
    {
        var type = ParseCatalogType(catalogType) ?? throw new ArgumentException("Tipo de catálogo inválido.");

        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("El código es obligatorio.");
        }

        var normalizedCode = code.Trim().ToUpperInvariant();
        ValidateOperationalCatalogCode(type, normalizedCode);
        var removed = await _repository.RemoveAsync(type, normalizedCode, ct);
        if (!removed)
        {
            throw new KeyNotFoundException("Registro no encontrado.");
        }

        await CommitAsync(ct);
    }

    private async Task CommitAsync(CancellationToken ct)
    {
        try { await _unitOfWork.CommitCatalogAsync(ct); }
        catch (IdempotentWriteConflictException ex)
        { throw new CatalogConflictException("Ya existe un registro con ese código.", ex); }
        catch (ConcurrentStateWriteConflictException ex)
        { throw new CatalogConflictException("El registro cambió concurrentemente. Recarga el catálogo.", ex); }
        catch (CatalogIntegrityWriteConflictException ex)
        { throw new CatalogConflictException("La operación incumple una restricción de integridad.", ex); }
    }

    private static bool IsOperational(CatalogTypeKey type) => type is CatalogTypeKey.AccountTypes or CatalogTypeKey.TransactionTypes;

    private static void ValidateOperationalCatalogCode(CatalogTypeKey type, string code)
    {
        if (type is not (CatalogTypeKey.TransactionTypes or CatalogTypeKey.AccountTypes)) return;
        var enumType = type == CatalogTypeKey.AccountTypes ? typeof(AccountTypeEnum) : typeof(TransactionTypeEnum);
        if (!int.TryParse(code, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            || code != value.ToString(CultureInfo.InvariantCulture)
            || !Enum.IsDefined(enumType, value))
            throw new ArgumentException(type == CatalogTypeKey.AccountTypes
                ? "El código debe corresponder a un tipo de cuenta soportado por el dominio (1 a 3)."
                : "El código debe corresponder a un tipo de transacción soportado por el dominio (1 a 5).");
    }

    private static void ValidateOperationalCatalog(CatalogTypeKey type, string code, CatalogTypeUpsertRequest request)
    {
        if (type is not (CatalogTypeKey.TransactionTypes or CatalogTypeKey.AccountTypes)) return;
        ValidateOperationalCatalogCode(type, code);
        var canonicalName = (type, code) switch
        {
            (CatalogTypeKey.AccountTypes, "1") => "Cuenta corriente",
            (CatalogTypeKey.AccountTypes, "2") => "Cuenta de ahorros",
            (CatalogTypeKey.AccountTypes, "3") => "Depósito electrónico",
            (CatalogTypeKey.TransactionTypes, "1") => "Crédito",
            (CatalogTypeKey.TransactionTypes, "2") => "Débito",
            (CatalogTypeKey.TransactionTypes, "3") => "Prenotificación",
            (CatalogTypeKey.TransactionTypes, "4") => "Reversión",
            (CatalogTypeKey.TransactionTypes, "5") => "Devolución",
            _ => throw new ArgumentException("Código no soportado.")
        };
        if (!string.Equals(request.Name!.Trim(), canonicalName, StringComparison.Ordinal))
            throw new ArgumentException($"El nombre operativo es fijo: {canonicalName}. Utiliza la descripción para información administrativa.");
        if (request.Name!.Trim().Length > 100 || request.Description?.Trim().Length > 200)
            throw new ArgumentException("El nombre admite hasta 100 caracteres y la descripción hasta 200.");
    }

    private static string? ValidateRequest(CatalogTypeUpsertRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Code)) return "El código es obligatorio.";
        if (string.IsNullOrWhiteSpace(request.Name)) return "El nombre es obligatorio.";
        return null;
    }

    private static CatalogTypeKey? ParseCatalogType(string value)
        => value.Trim().ToLowerInvariant() switch
        {
            "document-types" => CatalogTypeKey.DocumentTypes,
            "gender-types" => CatalogTypeKey.GenderTypes,
            "person-types" => CatalogTypeKey.PersonTypes,
            "phone-types" => CatalogTypeKey.PhoneTypes,
            "email-types" => CatalogTypeKey.EmailTypes,
            "address-types" => CatalogTypeKey.AddressTypes,
            "transaction-codes" => CatalogTypeKey.TransactionCodes,
            "account-types" => CatalogTypeKey.AccountTypes,
            "transaction-types" => CatalogTypeKey.TransactionTypes,
            _ => null
        };
}
