# 0002. .NET 10 con versiones centralizadas y analizadores como errores

## Contexto

.NET 8 termina su soporte en noviembre de 2026. La prueba pide .NET 7 o superior.

## Decisión

- `net10.0`, la versión con soporte extendido vigente, fijada en `backend/global.json`.
- Versiones de todos los paquetes en un solo archivo (`Directory.Packages.props`) y una única
  fuente de paquetes (`nuget.config`).
- `Directory.Build.props` activa los analizadores recomendados, exige el estilo de `.editorconfig`
  al compilar y trata las advertencias como errores. `dotnet format --verify-no-changes` es una
  puerta del CI.
- Las vulnerabilidades conocidas de los paquetes (avisos NU1901 a NU1904 de NuGet), directas o
  transitivas, se muestran en cada compilación local sin romperla y son un **error en el CI**
  (`dotnet restore -p:AuditoriaEstricta=true`), que además se ejecuta una vez por semana. Así un
  aviso nuevo no impide a nadie compilar una corrección, pero tampoco llega a `main` ni pasa
  inadvertido.
- Las versiones del archivo central valen también para los paquetes transitivos: cuando uno llega
  con una vulnerabilidad, se fija ahí su versión corregida.

## Alternativas

- **.NET 11**: es una versión de soporte corto; no conviene para algo que debe mantenerse.
- **Versiones en cada proyecto**: seis proyectos terminan con versiones distintas del mismo paquete.

## Consecuencias

- Un SDK más nuevo de la misma versión puede traer analizadores nuevos y hacer fallar el CI con
  código que antes pasaba. Es deliberado: el aviso aparece en el momento de actualizar.
- La imagen de ejecución es `aspnet:10.0-alpine`; como no trae datos de culturas, todos los
  mensajes de validación están escritos en el código, en español.
