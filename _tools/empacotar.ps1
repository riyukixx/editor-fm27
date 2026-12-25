# Junta o app, o mod, os mapas aprovados e o Python solto numa pasta e num zip, para usar em outro PC. Nao publica nada.
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$app = Join-Path $raiz 'stages\02_implementar\output'
$medidos = Join-Path $raiz 'stages\01_mapear\output'
$saida = Join-Path $raiz 'stages\04_empacotar\output'
# O BepInEx oficial, sem mudanca. O numero abaixo e o do arquivo baixado de builds.bepinex.dev em 25/12/2026 e comparado com o que ja rodava no FM.
$bepinex = Join-Path $PSScriptRoot 'pacote\bepinex\BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793+dbc82f0.zip'
if (-not (Test-Path -LiteralPath $bepinex) -or (Get-FileHash -LiteralPath $bepinex).Hash -ne '5B63D7D0E92A2448CCD13B738FF95FF1CC1026C6D718555D4DF8E6C824953AC4') { Write-Output 'Falta o zip do BepInEx 793 (https://builds.bepinex.dev/projects/bepinex_be), ou ele nao e o conferido.'; exit 1 }
foreach ($c in "$app\check.md", "$app\check-app.md", "$medidos\check.md", "$medidos\check-clube.md") {
    if (-not (Test-Path $c) -or (Get-Content $c -TotalCount 1) -ne 'pass') { Write-Output "$c nao diz pass."; exit 1 }
}
$versao = (Get-Item "$app\Editor FM27.exe").VersionInfo.FileVersion -replace '\.0$', ''
$nome = "Editor FM27 $versao"
$pasta = Join-Path $saida $nome
$zip = "$pasta.zip"
foreach ($x in $pasta, $zip) { if (Test-Path $x) { Remove-Item $x -Recurse -Force } }
$medidor = Join-Path $pasta 'medidor'
$mapas = Join-Path $medidor 'stages\01_mapear\output'
New-Item -ItemType Directory -Force "$pasta\mod", "$medidor\_tools", "$medidor\.build", $mapas | Out-Null

Copy-Item "$app\Editor FM27.exe" $pasta
Copy-Item (Join-Path $PSScriptRoot 'pacote\*.cmd') $pasta
Copy-Item (Join-Path $raiz 'README.pt-BR.md') "$pasta\LEIA-ME.txt"
Copy-Item (Join-Path $raiz 'README.md') "$pasta\README.txt"
Copy-Item (Join-Path $raiz 'LICENSE') "$pasta\LICENCA.txt"
Copy-Item "$app\EditorInGame.dll", (Join-Path $PSScriptRoot 'pacote\instalar.ps1') "$pasta\mod"
Copy-Item -LiteralPath $bepinex "$pasta\mod\bepinex.zip"
Copy-Item (Join-Path $PSScriptRoot 'pacote\bepinex\licencas') "$pasta\mod\licencas do BepInEx" -Recurse
Copy-Item (Join-Path $PSScriptRoot 'mapear_*.py'), (Join-Path $PSScriptRoot 'refazer_mapas.py'), (Join-Path $PSScriptRoot 'correlacionar.py'), (Join-Path $PSScriptRoot 'medir_ca.py') "$medidor\_tools"
Copy-Item (Join-Path $raiz '.build\Coletar.exe'), (Join-Path $raiz '.build\Despejar.exe') "$medidor\.build"
# So os aprovados, e da checagem so a primeira linha: o resto cita jogadores do save em que foi medida.
foreach ($m in Get-ChildItem $medidos -Filter 'mapa*.json') {
    $check = $m.BaseName -replace '^mapa', 'check'
    $origem = Join-Path $medidos "$check.md"
    if ((Test-Path $origem) -and (Get-Content $origem -TotalCount 1) -eq 'pass') {
        Copy-Item $m.FullName $mapas
        [IO.File]::WriteAllText("$mapas\$check.md", "pass`r`n")
    }
}
& py.exe -3.12 (Join-Path $PSScriptRoot 'pacote\python_solto.py') "$medidor\python"
if ($LASTEXITCODE -ne 0) { Write-Output 'O Python solto nao montou.'; exit 1 }

# O nome do usuario deste PC nao pode ir junto.
$dono = [Text.Encoding]::GetEncoding(28591)
$achados = Get-ChildItem $pasta -Recurse -File | Where-Object { $t = $dono.GetString([IO.File]::ReadAllBytes($_.FullName)); $t.IndexOf("Users\$env:USERNAME", [StringComparison]::OrdinalIgnoreCase) -ge 0 -or $t.IndexOf("Users/$env:USERNAME", [StringComparison]::OrdinalIgnoreCase) -ge 0 }
if ($achados) { Write-Output 'Estes arquivos citam a pasta do usuario deste PC:'; $achados | ForEach-Object { $_.FullName }; exit 1 }

Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($pasta, $zip, 'Optimal', $true)
$n = Get-ChildItem $pasta -Recurse -File | Measure-Object Length -Sum
Write-Output ('OK: {0} ({1} arquivos, {2:n0} MB; zip {3:n0} MB)' -f $zip, $n.Count, ($n.Sum / 1MB), ((Get-Item $zip).Length / 1MB))