-- Estas consultas no venían incluidas en el proyecto
-- Solo lectura, os ea no modifican datos
-- Cambiar el 1 por el id del espacio que corresponda si es otro

-- ver los ids de los espacios
SELECT id_espacio, nombre FROM espacio ORDER BY id_espacio;

-- confirmar que existen los 7 indices
SELECT indexname FROM pg_indexes
WHERE schemaname = 'public' AND indexname LIKE 'ix_%'
ORDER BY 1;

-- con indice: busca por espacio y fecha (ix_solicitud_espacio_fecha)
EXPLAIN ANALYZE
SELECT id_solicitud, hora_inicio, hora_fin
FROM solicitud
WHERE id_espacio = 1 AND fecha = '2026-12-03';

-- sin indice: busca por asignatura (Seq Scan)
EXPLAIN ANALYZE
SELECT id_solicitud
FROM solicitud
WHERE asignatura = 'Programación para Internet';

-- funcion de conflictos: usa los indices de solicitud y horario_institucional
-- bloqueo no tiene indice (tiene pocas filas); en esa tabla hace Seq Scan
EXPLAIN
SELECT * FROM fn_conflictos_espacio(1, '2026-12-03', '08:00', '10:00');