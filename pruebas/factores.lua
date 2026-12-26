-- Factores: lo que se muestra al tocar un número. APP = carpeta de la app, OUT = carpeta de salida.
package.path = APP .. "/motor/runtime/lua/?.lua;" .. package.path
local json, good, bad = require("dkjson"), 0, 0
local OUTF = io.open(OUT .. "factores.txt", "w")
local function check(n, ok, x) if ok then good = good + 1 else bad = bad + 1 end OUTF:write((ok and "ok    " or "FALLA ") .. n .. "  " .. tostring(x or "") .. "\n") OUTF:flush() end
local ok, e = xpcall(function()
	if not OV_call then dofile(APP .. "/motor/puente.lua") end
	local function call(a, x) local r = json.decode(OV_call(a, x or "")) if not r.ok then error(a .. ": " .. tostring(r.error) .. tostring(r.trace)) end return r.data end
	local function rd(f) local h = io.open(APP .. "/ejemplos/" .. f, "rb") local t = h:read("*a") h:close() return t end
	call("goal", rd("meta.xml")) call("currentXml", rd("actual.xml")) call("skill", "Ice Strike")
	local function life() return build.calcsTab.mainOutput.Life end
	local before, rev = build.calcsTab.mainOutput.TotalDPS, build.outputRevision
	for _, side in ipairs({ "cur", "goal" }) do
		local m, n repeat m, n = call("measure", json.encode({ side = side, ms = 200 })), (n or 0) + 1 until m.done >= m.total or n > 400
		check("mide todo: " .. side, m.done == m.total and m.total > 40, m.done .. "/" .. m.total)
	end
	check("medir no cambia el personaje", build.calcsTab.mainOutput.TotalDPS == before and build.outputRevision == rev)
	local on = true for _, g in ipairs(build.skillsTab.socketGroupList) do for _, x in ipairs(g.gemList) do if x.enabled == false then on = false end end end check("las gemas quedan encendidas", on)
	local byName = {}
	for _, sd in ipairs(build.displayStats) do byName[sd.stat or ""] = sd end
	for _, st in ipairs({ "AverageDamage", "TotalDPS", "Speed", "CritChance", "Life", "Mana", "FireResist", "TotalEHP", "Evasion", "Str" }) do
		local o = build.calcsTab.mainOutput[st]
		if type(o) == "number" and o ~= 0 then
			local w repeat w = call("measure", json.encode({ side = "cur", ms = 500 })) until w.done >= w.total
			local f = call("factors", json.encode({ side = "cur", id = st })) local moved, empty, tree = 0, 0, 0
			for _, r in ipairs(f.rows) do if (r.impact or 0) ~= 0 then moved = moved + 1 if #r.lines == 0 then empty = empty + 1 end if r.group == "Árbol" then tree = tree + 1 end end end
			check("factores de " .. st, moved > 0 and (empty == 0 or st == "x"), moved .. " mueven, " .. tree .. " del árbol, " .. empty .. " sin texto, " .. #f.rows .. " en total")
			-- cada pasiva medida da lo mismo que quitarla de verdad
			local bad2, seen = {}, 0
			for _, r in ipairs(f.rows) do local node = r.node and build.spec.allocNodes[r.node]
				if node and #(node.depends or {}) == 1 and seen < 3 and (r.impact or 0) ~= 0 and not r.key:find("item") then
					seen = seen + 1 call("treeClick", json.encode({ id = r.node, side = "cur", mode = 0 })) local now = build.calcsTab.mainOutput[st] call("treeReset")
					local fact = f.value - r.impact if math.abs(fact - now) > math.max(1, math.abs(now) * 1e-6) then bad2[#bad2 + 1] = r.name .. " " .. fact .. "/" .. now end
				end
			end
			check("  igual que quitarla del árbol", #bad2 == 0, seen .. " " .. table.concat(bad2, "; "))
		end
	end
	local f = call("factors", json.encode({ side = "cur", id = "TotalDPS" })) check("tras volver al árbol real, hay que medir otra vez", f.done == 0 and f.rows[1].impact == nil and #f.rows > 0, f.done)
	-- la suma de una resistencia es exacta
	call("currentXml", rd("actual.xml")) local m repeat m = call("measure", json.encode({ side = "cur", ms = 500 })) until m.done >= m.total
	f = call("factors", json.encode({ side = "cur", id = "ColdResist" })) local sum, pen = 0, nil for _, r in ipairs(f.rows) do sum = sum + (r.impact or 0) if r.name:find("Penalización") then pen = r end end
	check("resistencia: aportes menos la penalización", pen and math.abs(sum + tonumber(pen.lines[1]:match("%-?%d+")) - f.value) < 1.01, sum .. " " .. (pen and pen.lines[1] or "?") .. " = " .. f.value)
	check("número inexistente no rompe", #call("factors", json.encode({ side = "cur", id = "Nada" })).rows == 0)
end, debug.traceback)
if not ok then check("sin errores internos", false, e) end
OUTF:write("TOTAL ", good, " bien, ", bad, " mal\n") OUTF:close()
