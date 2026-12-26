-- Tercer set de armas, pasivas sin conectar, etapas de la build y fichas de ítems y gemas
local OUTF = io.open(OUT .. "detalles.txt", "w")
local bad, good = 0, 0
local function check(name, ok, extra) if ok then good = good + 1 else bad = bad + 1 end OUTF:write(ok and "ok    " or "FALLA ", name, extra ~= nil and ("  " .. tostring(extra)) or "", "\n") OUTF:flush() end
local ok, e = xpcall(function()
	dofile(APP .. "/codigo/puente.lua")
	local json = require "dkjson"
	local function read(f) local h = io.open(APP .. f, "rb") local s = h:read("*a") h:close() return s end
	local text, meta = read("/pruebas/personaje.json"), read("/ejemplos/meta.xml")
	local function call(a, p) local r = json.decode(OV_call(a, p)) return r.data, r.error, r.trace end
	local function load(f) local c = json.decode(text) if f then f(c.character) end local s, err, t = call("currentChar", json.encode(c)) if not s then check("carga", false, tostring(err) .. (t or "")) error("no cargó") end return s end
	local function tiene(id) return build.spec.allocNodes[id] ~= nil end

	-- Master at Arms: tercer set y pasivas que dependen de una elección
	local function duelista(opcion, hashes, over) return function(c)
		c.class = "Master at Arms" c.passives.hashes = hashes or { 62386, 42459, 635, 65349, 2714, 56149, 34463, 50042, 13437, 8478 }
		c.passives.specialisations = { set1 = { 13437 }, set2 = { 8478 }, set3 = { 18262 } }
		c.passives.skill_overrides = over or {} if opcion then c.passives.skill_overrides["635"] = { name = opcion } end
		for _, it in ipairs(c.equipment) do if it.inventoryId == "Weapon" then local copy = json.decode(json.encode(it)) copy.id, copy.inventoryId = "tercera", "Weapon3" c.equipment[#c.equipment + 1] = copy break end end
	end end
	local s = load(duelista("Mutewind"))
	check("casilleros de la banda elegida", tiene(54987) and tiene(26959) and tiene(38214) and #s.lost == 0, table.concat(s.notes, " | "))
	check("tres sets de armas", build.itemsTab:GetWeaponSetCount() == 3)
	local arma for _, g in ipairs(s.gear) do if g.slot == "Weapon 1 Set 3" then arma = g end end
	check("el arma del set 3 se ve en Equipo", arma and arma.label == "Arma (set 3)" and arma.cur ~= nil, arma and arma.label)
	local st = call("sets") check("el set 3 tiene su arma, sus pasivas y su comparación", #st.cur.sets == 3 and st.cur.sets[3].main ~= nil and st.cur.sets[3].points == 1 and #st.cur.changes == 2 and st.cur.changes[2].to == 3, #st.cur.sets)
	local t = call("treeState") check("puntos del set 3 en el árbol", t.cur.points.set3 == 1)
	local it = call("item", read("/pruebas/arma.txt")) local h3 for _, x in ipairs(it and it.slots or {}) do h3 = h3 or x.slot == "Weapon 1 Set 3" end check("un arma copiada se prueba en el set 3", h3)
	s = load(duelista("Redblade")) check("otra banda, otras pasivas", tiene(29066) and tiene(15479) and tiene(15234) and not tiene(54987) and #s.lost == 0, table.concat(s.notes, " | "))
	s = load(duelista(nil, nil, { ["2714"] = { name = "Lightning Strikes" } })) check("la banda sale del nombre de la pasiva", tiene(5252) and tiene(9029) and #s.lost == 0, table.concat(s.notes, " | "))
	s = load(duelista(nil)) check("sin banda: dice cuáles son", #s.lost == 3 and table.concat(s.notes):find("Warband: Training", 1, true) ~= nil, table.concat(s.notes, " | "))
	-- pasivas sueltas del árbol común
	local sueltas = {} load() for id, n in pairs(build.spec.nodes) do if n.type == "Notable" and not n.ascendancyName and not n.alloc and not n.isQuestReward and n.path and #n.path > 6 and #sueltas < 2 then sueltas[#sueltas + 1] = id end end
	s = load(function(c) for _, id in ipairs(sueltas) do table.insert(c.passives.hashes, id) end end)
	check("pasivas sueltas: nombre y número", #s.lost == 2 and table.concat(s.notes):find(build.spec.nodes[sueltas[1]].dn, 1, true) ~= nil, table.concat(s.notes, " | "))
	s = load() check("sin avisos cuando está todo conectado", #s.lost == 0 and not table.concat(s.notes):find("conectar"), table.concat(s.notes, " | "))

	-- fichas
	local n, malas = 0, {}
	s = call("goal", meta)
	for _, g in ipairs(s.gear) do for _, side in ipairs({ "cur", "goal" }) do local item = g[side] if item then
		local r, err, tr = call("tip", json.encode({ side = side, item = item.iid, slot = g.slot })) n = n + 1
		if not r or #r.lines < 2 or not r.lines[1].t:find(item.u or item.name:match("^[^,]+"), 1, true) then malas[#malas + 1] = item.name .. " / " .. tostring(r and r.lines[1].t or err) .. (tr or "") end
		for _, l in ipairs(r and r.lines or {}) do if l.t and (l.t:find("Tip:") or l.t:find("Removing")) then malas[#malas + 1] = l.t end end
	end end end
	check("ficha de cada ítem (" .. n .. ")", n > 10 and #malas == 0, malas[1]) n, malas = 0, {}
	local iconos, sin = 0, {}
	for _, g in ipairs(s.gems) do for _, x in ipairs(g.gems) do
		local gd for _, d in pairs(data.gems) do if d.name == x.name then gd = d end end
		if x.icon then iconos = iconos + 1 elseif gd and not gd.grantedEffect.support then sin[#sin + 1] = x.name end
		for side, a in pairs({ cur = x.atCur, goal = x.atGoal }) do local r, err, tr = call("tip", json.encode({ side = side, g = a.g, i = a.i })) n = n + 1 if not r or #r.lines < 2 then malas[#malas + 1] = x.name .. " " .. tostring(err) .. (tr or "") elseif not r.lines[1].t:find(x.name, 1, true) then malas[#malas + 1] = x.name .. " / " .. r.lines[1].t end end
	end end
	check("ficha de cada gema (" .. n .. ")", n > 5 and #malas == 0, malas[1])
	check("cada gema tiene su ícono", iconos > 2 and #sin == 0, table.concat(sin, ", "))
	-- fotos
	local claves = {} for l in read("/arte/fotos/indice.txt"):gmatch("[^\n]+") do claves[l:match("^[^\t]+")] = true end
	local fg, fi, tg = {}, {}, 0 for _, g in ipairs(s.gems) do for _, x in ipairs(g.gems) do tg = tg + 1 if x.icon and not claves["g:" .. x.icon] then fg[#fg + 1] = x.icon end end end
	for name, l in pairs(data.itemBasesByName) do if not claves["b:" .. l[1].name] then fi[#fi + 1] = name end end
	check("hay foto para cada gema del ejemplo", #fg == 0, table.concat(fg, ", ")) check("hay foto para cada base de ítem", #fi == 0, #fi .. " " .. tostring(fi[1]))
	local todas, faltan = 0, {} for _, gem in pairs(data.gems) do local ic = gem.grantedEffect and gem.grantedEffect.icon if gem.grantedEffect and not gem.grantedEffect.support then todas = todas + 1 if not ic or not claves["g:" .. ic] then faltan[#faltan + 1] = gem.name end end end
	check("fotos de todas las habilidades del juego (" .. todas .. ")", #faltan < todas * 0.03, #faltan .. " sin foto: " .. table.concat(faltan, ", ", 1, math.min(12, #faltan)))

	-- etapas: tres árboles con nombre y sus equipos y gemas
	check("una build de una sola etapa no ofrece elegir", #s.loadouts == 1 or #s.loadouts == 0, #s.loadouts)
	local function varias(xml, tag, nombres, atrib)
		local a, b = xml:find("<" .. tag .. "%s.-</" .. tag .. ">") local bloque, out = xml:sub(a, b), {}
		for i, nom in ipairs(nombres) do local cab, resto = bloque:match("^(<[^>]*>)(.*)$") cab = cab:gsub('%stitle="[^"]*"', ""):gsub('%sid="[^"]*"', "") out[i] = cab:gsub(">$", ' title="' .. nom .. '"' .. (atrib and ' id="' .. i .. '"' or "") .. ">", 1) .. resto end
		return xml:sub(1, a - 1) .. table.concat(out, "\n") .. xml:sub(b + 1)
	end
	local tres = varias(varias(varias(meta, "Spec", { "Leveling", "Early Maps", "Late" }), "ItemSet", { "leveling", "early  maps", "LATE" }, true), "SkillSet", { "A", "B", "C" }, true)
	s = call("goal", tres) check("tres etapas para elegir", s and #s.loadouts == 3 and s.loadouts[2] == "Early Maps", s and table.concat(s.loadouts, ", "))
	s = call("loadout", "2") check("elegir una mueve árbol, equipo y gemas", s.loadout == 2 and s.stages.tree.sel == 2 and s.stages.items.sel == 2 and s.stages.skills.sel == 2, s.stages.tree.sel .. s.stages.items.sel .. s.stages.skills.sel)
	s = call("stage", "3,1,2,1") check("elegir cada parte por separado", s.stages.tree.sel == 3 and s.stages.items.sel == 1 and s.stages.skills.sel == 2, s.stages.tree.sel .. s.stages.items.sel .. s.stages.skills.sel)
	s = call("goal", varias(meta, "ItemSet", { "Barato", "Final" }, true)) check("un solo árbol con dos equipos también se elige", #s.loadouts == 2 and s.loadouts[1] == "Barato", table.concat(s.loadouts, ", "))
	s = call("loadout", "2") check("y cambia el equipo", s.stages.items.sel == 2 and s.loadout == 2)
end, debug.traceback)
if not ok then check("sin errores", false, e) end
OUTF:write(("TOTAL %d bien, %d mal\n"):format(good, bad)) OUTF:close() os.exit(0)
