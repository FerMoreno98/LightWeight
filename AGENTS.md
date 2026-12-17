# Reglas del proyecto — LightWeight

## Testing en Backend (.NET)

- Escribir **únicamente tests unitarios puros** cubriendo `Domain` y `Application` (xUnit + NSubstitute).
- Mantener los proyectos `*.UnitTests.csproj` referenciando **solo** `*.Domain` y `*.Application`.
- **No** añadir tests de integración, tests de la capa `Api`, tests de contenedor DI ni tests contra disco/base de datos (`Infrastructure`), ni añadir referencias a `*.Api` o `*.Infrastructure` en `*.UnitTests.csproj`, salvo que el usuario lo pida explícitamente.
- Antes de introducir cualquier patrón o estructura nueva en un módulo, revisar y ceñirse a las convenciones ya existentes en el resto de módulos del repositorio.

## Flujo de trabajo y explicaciones

- Dividir las features grandes en bloques pequeños o medianos bien cerrados (p. ej. Dominio + Aplicación + Infraestructura + Tests antes de pasar a API o Frontend).
- Al proponer o implementar decisiones técnicas (DDD, CQRS, persistencia, seguridad), explicar de forma clara el criterio técnico detrás de cada elección.
