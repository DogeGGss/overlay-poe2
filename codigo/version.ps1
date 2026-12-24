# Prepara una versión: compila y escribe version.json con la huella de cada archivo. No publica nada.
param([Parameter(Mandatory=$true)][string]$Version, [string]$Notas = "", [switch]$SinCompilar)
$ErrorActionPreference = "Stop"
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "La version va como 0.2.0" }
$raiz = (Get-Item (Join-Path $PSScriptRoot "..")).FullName.TrimEnd('\')
if (-not $SinCompilar) { & "$PSScriptRoot\compilar.cmd"; if ($LASTEXITCODE) { throw "No compila" } }
$sha = [Security.Cryptography.SHA256]::Create()
$lista = foreach ($f in [IO.Directory]::GetFiles($raiz, "*", "AllDirectories") | Sort-Object) {
  $r = $f.Substring($raiz.Length + 1).Replace('\', '/')
  if ($r -match '^(\.git|\.nueva|\.anterior)(/|$)' -or $r -in "version.json", "pruebas.exe", ".gitattributes", ".gitignore") { continue }
  $b = [IO.File]::ReadAllBytes($f)
  @{ r = $r; h = [BitConverter]::ToString($sha.ComputeHash($b)).Replace("-", "").ToLower(); t = $b.Length }
}
Add-Type -AssemblyName System.Web.Extensions
$js = New-Object Web.Script.Serialization.JavaScriptSerializer; $js.MaxJsonLength = 20000000
$j = $js.Serialize(@{ version = $Version; tag = "v$Version"; notas = $Notas; archivos = @($lista) })
[IO.File]::WriteAllText("$raiz\version.json", $j, (New-Object Text.UTF8Encoding $false))
"Version ${Version}: $(@($lista).Count) archivos"
