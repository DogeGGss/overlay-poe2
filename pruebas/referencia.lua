arg={} package.path="../runtime/lua/?.lua;../runtime/lua/?/init.lua;"..package.path package.cpath="../runtime/?.dll;"..package.cpath
io.read=function() return nil end
dofile("HeadlessWrapper.lua")
for _,n in ipairs({"actual","meta"}) do
 local f=io.open(APP.."/ejemplos/"..n..".xml","rb") local x=f:read("*a") f:close()
 loadBuildFromXML(x,n) runCallback("OnFrame")
 local o=io.open(OUT..n..".ref","w") for k,v in pairs(build.calcsTab.mainOutput) do if type(v)=="number" then o:write(k,"\t",("%.12g"):format(v),"\n") end end o:close()
end
