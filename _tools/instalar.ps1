# Copia o mod compilado para o BepInEx do FM. Use -Remover para tirar.
param(
    [string]$Jogo = 'C:\Program Files (x86)\Steam\steamapps\common\Football Manager 27',
    [switch]$Remover
)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$destino = Join-Path $Jogo 'BepInEx\plugins\EditorInGame'
$dll = Join-Path $destino 'EditorInGame.dll'
$mapas = 'mapa.json', 'mapa-clube.json'
# Opcionais: cada um so vai se a checagem dele disser pass; senao o editor abre sem aquelas telas.
$opcionais = @{ 'mapa-extra.json' = 'check-extra.md'; 'mapa-estadio.json' = 'check-estadio.md'; 'mapa-ca.json' = 'check-ca.md'; 'mapa-caracteristicas.json' = 'check-caracteristicas.md'; 'mapa-comissao.json' = 'check-comissao.md'; 'mapa-instalacoes.json' = 'check-instalacoes.md'; 'mapa-transferencia.json' = 'check-transferencia.md'; 'mapa-veteranos.json' = 'check-veteranos.md'; 'mapa-contrato.json' = 'check-contrato.md'; 'mapa-mercado.json' = 'check-mercado.md'; 'mapa-treino.json' = 'check-treino.md'; 'mapa-fornada.json' = 'check-fornada.md' }
if (Get-Process fm -ErrorAction Ignore) { Write-Output 'Feche o Football Manager antes.'; exit 1 }

if ($Remover) {
    foreach ($m in $mapas + @($opcionais.Keys)) { $x = Join-Path $destino $m; if (Test-Path $x) { Remove-Item $x } }
    if (Test-Path $dll) { Remove-Item $dll; Write-Output 'Mod removido.' } else { Write-Output 'O mod nao estava instalado.' }
    exit 0
}
foreach ($c in '01_mapear\output\check.md', '01_mapear\output\check-clube.md', '02_implementar\output\check.md') {
    $check = Join-Path $raiz "stages\$c"
    if (-not (Test-Path $check) -or (Get-Content $check -TotalCount 1) -ne 'pass') { Write-Output "stages\$c nao diz pass."; exit 1 }
}
New-Item -ItemType Directory -Force $destino | Out-Null
Copy-Item (Join-Path $raiz 'stages\02_implementar\output\EditorInGame.dll') $dll -Force
foreach ($m in $mapas) { Copy-Item (Join-Path $raiz "stages\01_mapear\output\$m") (Join-Path $destino $m) -Force }
foreach ($m in $opcionais.Keys) {
    $mapa = Join-Path $raiz "stages\01_mapear\output\$m"
    $check = Join-Path $raiz "stages\01_mapear\output\$($opcionais[$m])"
    if ((Test-Path $mapa) -and (Test-Path $check) -and (Get-Content $check -TotalCount 1) -eq 'pass') { Copy-Item $mapa (Join-Path $destino $m) -Force }
}
Write-Output "Instalado em $dll"
