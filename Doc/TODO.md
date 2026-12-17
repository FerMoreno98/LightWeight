# TODO — Ideas y features futuras

Ideas y funcionalidades previstas para más adelante, con el contexto técnico acordado para retomarlas sin empezar de cero.

## Intérprete de datos con IA (Servidor MCP)

### Objetivo

Permitir consultar e interpretar el progreso de forma conversacional a partir de las proyecciones y cálculos deterministas del módulo `Dashboard` (evolución de peso y ritmo semanal, perímetros/pliegues, carga y RPE, bienestar, volumen semanal por músculo, tendencias de 1RM, fatiga intra-sesión y nutrición): por ejemplo, evaluar si el ritmo de bajada/subida de peso es adecuado, si conviene hacer una descarga o si toca cambiar de mesociclo.

### Enfoque elegido: empezar por un servidor MCP

- **Por qué MCP primero (en lugar de un chat integrado desde el día 1):**
  - **Coste de IA = 0 €** en el servidor: cada usuario conecta su propia suscripción (Claude, ChatGPT u otro cliente MCP) y usa el mejor modelo disponible.
  - **Sin mantenimiento de producto extra al principio:** evita construir y mantener UI de chat, streaming, historial de conversaciones y control de cuotas/abuso antes de validar si la experiencia aporta valor real entrenando.
  - **Descartado modelo local:** sin GPU el rendimiento/razonamiento no compensa, y pagar GPU dedicada saldría mucho más caro que una API.
- **Reutilización futura:** las *tools* de lectura diseñadas para el MCP son exactamente las mismas que consumiría un chat integrado en LightWeight (p. ej. con `Microsoft.Extensions.AI` y un modelo intermedio/económico) si más adelante se quiere una experiencia sin fricción para usuarios no técnicos.

### Filosofía de interpretación: rigor del dato, criterio libre

LightWeight está pensado para usuarios que saben de programación del entrenamiento y tienen su propia filosofía (volumen, intensidad, enfoque de descargas, contexto personal). Además, el valor real del MCP está en preguntas abiertas y multifactoriales (*"llevo 3 semanas estancado en X ejercicio, ¿por qué puede ser y qué sugieres?"*, *"según mi alimentación y mi NEAT, ¿por qué no bajo de peso?"*), que no se resuelven con reglas rígidas.

- **Qué SÍ fija el MCP (semántica y calidad del dato, cero dogma):** las descripciones y respuestas de las *tools* deben explicar con precisión qué significa cada métrica y sus límites para evitar alucinaciones o malas lecturas (p. ej., qué implica `lessPrecise` en 1RM con `reps + RIR > 15`, que las marcas pueden depender de `locationId`, que la media calórica semanal solo promedia `daysLogged`, o cómo se calculan el volumen semanal y la proteína de los últimos 7 días).
- **Qué NO impone el MCP:** ninguna escuela única ni reglas cerradas de programación. El modelo razona libremente adaptándose a los "moldes", contexto e instrucciones del usuario.
- **Prompts opcionales de MCP (de conveniencia):** opcionalmente se pueden ofrecer 1–2 prompts predefinidos no obligatorios (p. ej., investigar estancamiento en un ejercicio o cruzar peso + calorías + NEAT) como punto de partida rápido.

### Arquitectura y piezas técnicas previstas

- **Ubicación (capa de entrada transversal):** no acoplar el servidor MCP dentro de `Dashboard.Api`, sino exponerlo como una capa de entrada propia (p. ej. `src/App/LightWeight.Mcp` o en `LightWeight.App`) que despacha `IQuery`/`ICommand` a través de `IMediator`. Así `Dashboard` se mantiene estrictamente de solo lectura y, cuando se añadan acciones de escritura sobre `Training` o `BodyMetrics`, no hay que mover ni acoplar módulos entre sí.
- **SDK y transporte:** `ModelContextProtocol.AspNetCore` en `/api/mcp` usando **Streamable HTTP en modo stateless** (ya enrutado por Caddy bajo `/api/*` y sin estado de sesión en memoria).
- **Seguridad y aislamiento:** el `UserId` siempre sale del `ClaimsPrincipal` autenticado (nunca como parámetro de una *tool*). Anotar cada *tool* con metadatos MCP (`readOnlyHint`, `destructiveHint`) para que el cliente de IA pida confirmación antes de cualquier escritura. Separar permisos por *scope* (p. ej. `dashboard:read` vs `training:write`).
- **Base de datos de entrada (lectura):** exponer queries acotadas en `LightWeight.Dashboard.Application` (no volcar históricos completos como los endpoints de gráficas), reutilizando los stores y cálculos puros de `Calculations/`:
  - `get_overview`: resumen de últimas 8–12 semanas (peso semanal + ritmo, nutrición reciente, carga/bienestar, ejercicios que suben / a vigilar, rango disponible).
  - `get_body_composition`: medias semanales de peso, perímetros, pliegues y % de grasa en una ventana configurable.
  - `get_training_load`: carga, RPE medio, bienestar, nutrición alrededor de la sesión y volumen semanal por grupo muscular.
  - `get_strength_progress`: listado filtrable de ejercicios con 1RM estimado, tendencia y ubicación.
  - `get_exercise_detail`: progresión de 1RM (`lessPrecise`), fatiga intra-sesión por zona y últimas sesiones con series.
  - `get_nutrition_history`: medias semanales, `daysLogged` y proteína g/kg (y actividad/NEAT cuando exista).
- **Autenticación por fases:**
  - **Fase 1 (MVP rápido):** Personal Access Token (PAT) revocable en `Auth` (guardado hasheado con SHA-256) vía `Authorization: Bearer`. Usable al instante desde Gemini CLI, Claude Code, Cursor o MCP Inspector sin tocar `Caddyfile`.
  - **Fase 2 (clientes web/móvil de consumo):** OAuth 2.1 + PKCE + discovery `/.well-known/*` en `Auth` (y rutas en `Caddyfile` + pantalla de consentimiento en Angular) para conectar directamente desde Claude.ai, ChatGPT y Gemini web/móvil sin cambiar las *tools*.

### Hoja de ruta por fases

1. **v1 — Solo lectura (Bloques 1–3):**
   - **Bloque 1:** Queries MCP en `Dashboard.Application` + tests unitarios puros (xUnit + NSubstitute).
   - **Bloque 2:** Autenticación MCP en `Auth` (PAT en Fase 1; OAuth 2.1 en Fase 2) + UI mínima en perfil.
   - **Bloque 3:** Servidor MCP en `/api/mcp` (`ModelContextProtocol.AspNetCore`) + rate limiting + pruebas reales con cliente MCP.
2. **v2 — Escritura quirúrgica (cuando v1 esté validada):**
   - Exponer acciones concretas y acotadas reutilizando `Commands` existentes (p. ej. consultar/añadir series a plantillas de `Training`, registrar medidas en `BodyMetrics`), sin borrados destructivos masivos y teniendo en cuenta la nota de `Doc/TechnicalDebt.md` sobre editar plantillas ya entrenadas.

### Contexto que conviene añadir antes o a la vez

- **Objetivo actual del usuario** (definición, volumen, mantenimiento, ritmo objetivo): sin saber la fase actual, el modelo no puede juzgar si una tendencia de peso o rendimiento es positiva o una señal de alerta.
- **Metadatos de ciclos (macrociclo/mesociclo activo)** en `Dashboard` (fecha inicio/fin, semana actual, total de semanas y objetivo del bloque), para poder responder con criterio sobre descargas o cambio de mesociclo.

---

## Panel de administración

### Objetivo

Disponer de una vista privada en la propia aplicación para consultar métricas operativas y gestionar tareas básicas de soporte (cuántos usuarios hay, quién se ha registrado, actividad reciente, estado de integraciones o uso de almacenamiento) sin necesidad de conectarse por SSH ni abrir túneles contra la base de datos de producción.

### Por qué merece la pena (y alcance sano)

- **Visibilidad sin fricción:** responde al instante a preguntas operativas básicas manteniendo PostgreSQL cerrado a `127.0.0.1` en producción.
- **Evitar sobre-ingeniería:** no hace falta un backoffice genérico desde el día 1. Conviene empezar por una v1 estrictamente de solo lectura y añadir acciones operativas solo cuando duelan de verdad.
- **Privacidad por diseño:** coherente con `Doc/ProgressPhotos.md` y la política de logs, el panel solo muestra metadatos operativos (emails, fechas, contadores, bytes ocupados, estado de sync), nunca contenido privado cifrado (fotos E2EE) ni tokens/OTPs.

### Decisiones técnicas previstas

- **Autorización y roles (`Auth` + `LightWeight.App`):**
  - Introducir un rol de usuario (`User` / `Admin`) en `Auth` e incluir el claim `role` al emitir el JWT.
  - Configurar una política nombrada `Admin` en `LightWeight.App/Program.cs` (`RequireRole("Admin")`) aplicada a todos los endpoints administrativos.
  - **Asignación segura de admins:** definir los emails administradores por configuración de entorno (`Admin__Emails__0=...` en `.env` de producción / `appsettings.Development.json` en local), evaluados al emitir/refrescar el token, evitando endpoints públicos de auto-promoción o semillas hardcodeadas en el repositorio.
  - **Frontend (`Angular`):** módulo/ruta lazy `/admin` protegida por un `adminGuard` (solo por UX; la seguridad real vive siempre en la API). El enlace en la navbar solo se muestra cuando el token contiene el rol `Admin`.
- **Aislamiento entre módulos (respetando el monolito modular):**
  - Los módulos siguen sin poder leer tablas de otros esquemas. Hay dos enfoques limpios posibles:
    1. **Endpoints admin por módulo (recomendado para v1 por simplicidad):** cada módulo expone sus consultas administrativas bajo su prefijo con `.RequireAuthorization("Admin")` (p. ej. `GET /api/auth/admin/users`, `GET /api/userprofile/admin/users`, `GET /api/bodymetrics/admin/storage-summary`, `GET /api/deviceintegration/admin/sync-status`) y la pantalla `/admin` del frontend compone la vista. Cero acoplamiento entre módulos en backend, cero tablas duplicadas y sin necesidad de migraciones de proyección ni *rebuild*.
    2. **Módulo `Admin` con read model por eventos (estilo `Dashboard`):** útil si más adelante se quieren KPIs históricos complejos (retención por cohortes, evolución de usuarios activos diarios/semanales) sin consultar múltiples módulos al vuelo.
- **Auditoría y seguridad adicional:**
  - Registrar en Serilog (sin datos sensibles) las acciones administrativas de escritura cuando existan (p. ej. revocar sesión o lanzar mantenimiento).
  - Aplicar rate limiting también a los endpoints de administración.

### Hoja de ruta por fases

1. **v1 — Visibilidad básica (solo lectura):**
   - **Bloque 1 (Backend — Auth + política):** claim `role` basado en `Admin:Emails`, política `"Admin"` en `Program.cs`, endpoint `GET /api/auth/admin/users` (email, fecha de registro, nº de dispositivos activos, última actividad) y `GET /api/userprofile/admin/users` (nombre y fase si tienen perfil) + tests unitarios puros.
   - **Bloque 2 (Backend — métricas rápidas):** resúmenes ligeros por módulo (total de sesiones en `Training`, nº de fotos y bytes en disco en `BodyMetrics`, integraciones conectadas en `DeviceIntegration`).
   - **Bloque 3 (Frontend):** ruta lazy `/admin`, `adminGuard` y dashboard mínimo con KPIs + tabla de usuarios con búsqueda/ordenación.
2. **v2 — Operación y soporte:**
   - Estado detallado de sincronizaciones de FatSecret (último sync, errores recientes).
   - Acciones operativas puntuales: revocar dispositivos/sesiones de un usuario, disparar manualmente el *rebuild* de `Dashboard` de un usuario o la limpieza de fotos huérfanas.
   - Opcional: modo *invite-only* (lista blanca de emails) si en algún momento se quiere controlar quién puede registrarse en producción.
3. **v3 — Catálogo global:**
   - Gestión desde UI del catálogo de ejercicios de `Training` (actualmente gestionado solo por seed en el arranque).
