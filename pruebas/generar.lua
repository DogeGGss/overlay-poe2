-- Arma dos builds válidas de Monje con el propio PoB, para el modo ejemplo y las pruebas.
local function equip(slot, raw) local it = new("Item"):Item(raw); assert(it.base, "base? " .. raw); it:BuildModList(); build.itemsTab:AddItem(it, true); build.itemsTab.slots[slot]:SetSelItemId(it.id) end
local function make(level, points, items, gems, config)
	newBuild()
	build.characterLevel, build.characterLevelAutoMode = level, false
	local spec = build.spec
	for id, c in pairs(spec.tree.classes) do if c.name == "Monk" then spec:SelectClass(id) end end
	for id, a in pairs(spec.curClass.classes or {}) do if a.name == "Invoker" then spec:SelectAscendClass(id) end end
	spec:BuildAllDependsAndPaths()
	local used = 0
	while used < points do
		local best
		for _, n in pairs(spec.nodes) do
			if not n.alloc and n.path and n.type == "Notable" and not n.ascendancyName and #n.path > 0 then
				if not best or #n.path < #best.path or (#n.path == #best.path and n.id < best.id) then best = n end
			end
		end
		if not best then break end
		used = used + #best.path
		spec:AllocNode(best)
	end
	for _, it in ipairs(items) do equip(it[1], it[2]) end
	build.itemsTab:PopulateSlots()
	for _, g in ipairs(gems) do build.skillsTab:PasteSocketGroup(g) end
	for k, v in pairs(config) do build.configTab.input[k] = v end
	build.configTab:BuildModList()
	build.mainSocketGroup = 1
	build.buildFlag = true
	runCallback("OnFrame")
	return build:SaveDB("x")
end
function OV_generar()
	local a = make(62, 45, {
		{ "Weapon 1", "Rarity: RARE\nStorm Pole\nGothic Quarterstaff\nImplicits: 0\n60% increased Physical Damage\nAdds 6 to 11 Cold Damage" },
		{ "Helmet", "Rarity: RARE\nEmber Veil\nHewn Mask\nImplicits: 0\n+52 to maximum Life\n+24% to Fire Resistance" },
		{ "Body Armour", "Rarity: RARE\nMist Coat\nPilgrim Vestments\nImplicits: 0\n+61 to maximum Life\n+31% to Cold Resistance\n+18% to Lightning Resistance" },
		{ "Gloves", "Rarity: RARE\nCold Grip\nStitched Gloves\nImplicits: 0\n8% increased Attack Speed\n+22% to Fire Resistance" },
		{ "Boots", "Rarity: RARE\nDusk Stride\nWrapped Sandals\nImplicits: 0\n20% increased Movement Speed\n+30% to Cold Resistance" },
		{ "Ring 1", "Rarity: RARE\nDull Loop\nIron Ring\nImplicits: 0\n+30 to maximum Mana" },
		{ "Ring 2", "Rarity: RARE\nRime Band\nSapphire Ring\nImplicits: 1\n+25% to Cold Resistance\n+35 to maximum Life" },
		{ "Amulet", "Rarity: RARE\nJade Charm\nJade Amulet\nImplicits: 1\n+12 to Dexterity\n+28 to maximum Energy Shield" },
		{ "Belt", "Rarity: RARE\nWolf Strap\nRawhide Belt\nImplicits: 0\n+55 to maximum Life" },
	}, { "Ice Strike 12/0  1\n", "Tempest Bell 10/0  1\n" }, { resistancePenalty = -60 })
	local b = make(90, 95, {
		{ "Weapon 1", "Rarity: RARE\nWinter Verdict\nGothic Quarterstaff\nImplicits: 0\n165% increased Physical Damage\nAdds 48 to 80 Cold Damage\n25% increased Attack Speed\n+4% to Critical Hit Chance" },
		{ "Helmet", "Rarity: RARE\nFrost Veil\nHewn Mask\nImplicits: 0\n+110 to maximum Life\n+40% to Fire Resistance\n+38% to Lightning Resistance" },
		{ "Body Armour", "Rarity: RARE\nMonk Shroud\nPilgrim Vestments\nImplicits: 0\n+140 to maximum Life\n+42% to Cold Resistance\n+40% to Lightning Resistance\n120% increased Evasion and Energy Shield" },
		{ "Gloves", "Rarity: RARE\nGale Grip\nStitched Gloves\nImplicits: 0\n16% increased Attack Speed\nAdds 14 to 22 Cold Damage to Attacks\n+40% to Fire Resistance" },
		{ "Boots", "Rarity: RARE\nSwift Tread\nWrapped Sandals\nImplicits: 0\n30% increased Movement Speed\n+41% to Lightning Resistance\n+26% to Chaos Resistance\n+90 to maximum Life" },
		{ "Ring 1", "Rarity: RARE\nStorm Loop\nTopaz Ring\nImplicits: 1\n+30% to Lightning Resistance\n+35% to Fire Resistance\n+80 to maximum Life" },
		{ "Ring 2", "Rarity: RARE\nRime Eye\nSapphire Ring\nImplicits: 1\n+30% to Cold Resistance\n+36% to Fire Resistance\nAdds 12 to 19 Cold Damage to Attacks" },
		{ "Amulet", "Rarity: RARE\nSoul Knot\nJade Amulet\nImplicits: 1\n+15 to Dexterity\n+60 to maximum Energy Shield\n40% increased Critical Hit Chance\n+45 to Intelligence\n+50 to Spirit" },
		{ "Belt", "Rarity: RARE\nOx Strap\nRawhide Belt\nImplicits: 0\n+120 to maximum Life\n+38% to Cold Resistance\n+27% to Chaos Resistance" },
	}, { "Ice Strike 20/20  1\nMartial Tempo 1/0  1\n", "Tempest Bell 20/0  1\n", "Herald of Ice 18/0  1\n" }, { resistancePenalty = -60, enemyIsBoss = "Pinnacle" })
	return a, b
end
