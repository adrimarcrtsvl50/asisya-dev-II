# 0002. .NET 10 con versiones centralizadas y analizadores como errores

## Contexto

.NET 8 termina su soporte en noviembre de 2026. La prueba pide .NET 7 o superior.

## Decisión

- `net10.0`, la versión con soporte extendido vigente, fijada en `backend/global.json`.
- Todas las versiones de paquetes van en `Directory.Packages.props`. Hay una sola fuente: `nuget.config`.
- `Directory.Build.props` activa los analizadores recomendados, exige el estilo de `.editorconfig` al compilar y trata las advertencias como errores.
- `dotnet format --verify-no-changes` es una puerta del CI.
- Los avisos NU1901 a NU1904 (vulnerabilidades directas o transitivas) se muestran en cada compilación local y no la rompen.
- En el CI son un error: `dotnet restore -p:AuditoriaEstricta=true`. Ese paso también corre una vez por semana.
- Un aviso nuevo no impide compilar una corrección. Tampoco llega a `main` ni pasa inadvertido.
- Las versiones del archivo central valen también para los paquetes transitivos. Si uno llega con vulnerabilidad, ahí se fija la versión corregida.

## Alternativas

- **.NET 11:** soporte corto. No conviene para algo que debe mantenerse.
- **Versiones en cada proyecto:** seis proyectos acaban con versiones distintas del mismo paquete.

## Consecuencias

- Un SDK más nuevo de la misma versión puede traer analizadores nuevos y hacer fallar el CI con código que antes pasaba. Es deliberado: el aviso aparece al actualizar.
- La imagen de ejecución es `aspnet:10.0-alpine`. No trae datos de culturas, así que los mensajes de validación están escritos en el código, en español.
