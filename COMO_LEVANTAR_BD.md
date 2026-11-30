# Cómo levantar PostgreSQL para el API

> ⚠ ADVERTENCIA: `docker compose down -v` elimina el volumen y TODOS los datos (usuarios, espacios, reservas). Úselo solo en una instalación nueva y vacía. Para el uso diario, ejecute `iniciar-backend.ps1`.

## Credenciales (todas iguales)

| Dato       | Valor            |
|------------|------------------|
| Host       | 127.0.0.1        |
| Puerto     | 5432             |
| Base       | reservas_ues     |
| Usuario    | reservas_admin   |
| Contraseña | reservas_ues123  |

## Opción A – Docker (recomendado)

Desde la carpeta del proyecto (`reservas-ues-fmo`):

```bash
# 1. Asegurate de tener el archivo .env (ya viene en el ZIP)
# 2. Si el contenedor viejo tenía OTRA contraseña, borrá el volumen:
docker compose down -v

# 3. Levantá PostgreSQL + pgAdmin
docker compose up -d

# 4. Esperá unos segundos y verificá
docker compose ps
docker logs reservas_db --tail 30
```

Cuando veas "database system is ready to accept connections", el API ya puede conectar.

pgAdmin: http://localhost:5050  
- Email: admin@ues.edu.sv  
- Password: admin123  

## Opción B – PostgreSQL instalado en Windows

1. Abrí pgAdmin o psql.
2. Creá usuario y base:

```sql
CREATE USER reservas_admin WITH PASSWORD 'reservas_ues123';
CREATE DATABASE reservas_ues OWNER reservas_admin;
```

3. Ejecutá el script:
   `db/reservas_ues_fmo.sql`
4. Luego:
   `db/seed_registro.sql`

## Verificar desde el API

```bash
cd backend/ReservasApi
dotnet run
```

Debe imprimir: `OK PostgreSQL conectado`

Luego abrí en el navegador:
http://localhost:5092/api/catalogos/health

## Si sigue fallando

1. ¿El puerto 5432 está ocupado por otro PostgreSQL?
   ```bash
   docker compose down
   # o cambiá el puerto en docker-compose.yml a "5433:5432"
   # y en appsettings.json Port=5433
   ```

2. ¿La contraseña del volumen viejo es distinta?
   Obligatorio: `docker compose down -v` y volver a `up -d`
   (esto RECREA la base vacía e importa el SQL).
