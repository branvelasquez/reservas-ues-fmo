-- Ejecutar en pgAdmin o psql si el registro falla por falta de datos.
-- No borra nada; solo inserta lo que falte.

INSERT INTO rol (id_rol, nombre_rol) VALUES
    (1, 'estudiante'),
    (2, 'docente'),
    (3, 'encargado')
ON CONFLICT (id_rol) DO NOTHING;

INSERT INTO carrera (nombre)
SELECT v.nombre
FROM (VALUES
    ('Ingeniería de Sistemas Informáticos'),
    ('Ingeniería Industrial'),
    ('Licenciatura en Informática')
) AS v(nombre)
WHERE NOT EXISTS (SELECT 1 FROM carrera c WHERE c.nombre = v.nombre);

INSERT INTO area_academica (nombre)
SELECT v.nombre
FROM (VALUES
    ('Área de Informática'),
    ('Área de Ingeniería'),
    ('Área de Ciencias Básicas')
) AS v(nombre)
WHERE NOT EXISTS (SELECT 1 FROM area_academica a WHERE a.nombre = v.nombre);

-- Verificar
SELECT 'roles' AS tabla, count(*) FROM rol
UNION ALL SELECT 'carreras', count(*) FROM carrera
UNION ALL SELECT 'areas', count(*) FROM area_academica;
