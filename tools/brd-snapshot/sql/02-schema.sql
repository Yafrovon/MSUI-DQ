SET SESSION group_concat_max_len = 200000;
SELECT TABLE_NAME, GROUP_CONCAT(COLUMN_NAME ORDER BY ORDINAL_POSITION SEPARATOR ',') AS columns
FROM information_schema.COLUMNS
WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME IN (
  'creature','creature_template','creature_spells','creature_movement','creature_movement_template',
  'creature_addon','creature_template_addon','creature_equip_template','creature_display_info_addon',
  'creature_loot_template','reference_loot_template','gameobject','gameobject_template','gameobject_loot_template',
  'item_template','areatrigger_teleport','script_texts','creature_groups','spawn_group','pool_creature','game_event_creature')
GROUP BY TABLE_NAME ORDER BY TABLE_NAME;
