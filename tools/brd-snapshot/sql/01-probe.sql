SELECT DATABASE() AS db, VERSION() AS version,
  (SELECT COUNT(*) FROM creature WHERE map=230) AS brd_spawns,
  (SELECT COUNT(*) FROM gameobject WHERE map=230) AS brd_objects,
  (SELECT COUNT(*) FROM areatrigger_teleport WHERE target_map=230) AS brd_teleports;
