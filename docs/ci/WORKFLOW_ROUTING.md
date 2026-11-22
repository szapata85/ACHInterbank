# GitHub Actions retiradas del repositorio

Los siete workflows de `.github/workflows/` fueron eliminados del codigo fuente. Este arbol no incluye definiciones de jobs de GitHub Actions. Los commits y pull requests no disparan dichos workflows desde esta rama cuando sus eliminaciones se publican en GitHub.

Esta limpieza no modifica pruebas .NET/Angular ni procesos operativos Quartz. Tampoco cambia las politicas de proteccion de ramas, checks externos, workflows existentes en otras ramas o configuraciones de GitHub fuera de este ZIP.

## Regla de ramas por alcance

Cada prompt funcional inicia en una rama nueva desde una base remota actualizada. No se reutiliza una rama con cambios no integrados de otro dominio.

```powershell
git switch <rama-base>
git pull --ff-only
git switch -c feature/<alcance-puntual>
git push -u origin feature/<alcance-puntual>
```

Antes de publicar, se revisan los commits y archivos que formarán el rango:

```powershell
git log --oneline origin/<rama>..HEAD
git diff --name-status origin/<rama>..HEAD
```

Un pull request que acumula dominios independientes debe aislarse en una rama nueva creada desde su base remota; no se reescribe, elimina ni fuerza la historia de la rama existente.
