# TODO — Ideas y features futuras

Ideas y funcionalidades previstas para más adelante, con el contexto técnico acordado para retomarlas sin empezar de cero.

## Servidor MCP

La consulta (tools, PAT y OAuth 2.1) y la planificación de entrenamientos (crear programas, y crear, editar y borrar plantillas con el permiso `training:write`) están terminadas; ver la sección *Servidor MCP* del `README.md`.

- **Pendiente: escritura en otros módulos.** Registrar medidas en `BodyMetrics`, por ejemplo. Necesita su propio *scope*, comprobado en cada tool, y las anotaciones `readOnlyHint` y `destructiveHint`.
- **Fuera de alcance por ahora:** borrar programas, iniciar mesociclos o semanas y leer programas compartidos por enlace sin copiarlos antes.
- **Criterio que se mantiene al tocar las tools:** las descripciones explican qué significa cada métrica y sus límites (p. ej. la precisión del 1RM o los días registrados de una media semanal), pero no imponen ninguna escuela de programación del entrenamiento. La excepción acordada son los landmarks de volumen de Mike Israetel (`get_volume_landmarks`): se ofrecen como punto de partida para intermedios y avanzados, y el historial del usuario pesa más.
- **Pendiente: ritmo de peso objetivo.** La fase del macrociclo (volumen, definición o mantenimiento) ya llega al modelo, pero no el ritmo que busca el usuario (p. ej. −0,5 kg/semana), que ayudaría a juzgar si la tendencia es buena.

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
