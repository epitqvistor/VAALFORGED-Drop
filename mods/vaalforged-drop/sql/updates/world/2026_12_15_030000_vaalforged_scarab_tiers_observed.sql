-- Moves two scarabs of the mod vaalforged-drop to the tier their drop rate calls for: 105,776 scarabs from the scarab
-- vendor (ScarabEV, which draws by drop weight) put Trarthan Scarab of Surprising Alliances at 0.04% of scarabs, not
-- the 0.57% of its weight, and Trarthan Scarab of Renown at 0.30%, not 0.09%. The mod's weights follow the same data.

UPDATE vaalforged_scarab_tiers SET tier = 'mythic' WHERE item_id = 'Metadata/Items/Scarabs/ScarabMercenaries4';
UPDATE vaalforged_scarab_tiers SET tier = 'rare' WHERE item_id = 'Metadata/Items/Scarabs/ScarabMercenaries3';
