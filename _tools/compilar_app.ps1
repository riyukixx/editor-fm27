# Compila o app (app\) com o csc.exe do Windows e roda o teste dele. Nao mexe no jogo.
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$saida = Join-Path $raiz 'stages\02_implementar\output'
$refs = Join-Path $raiz '.build'
New-Item -ItemType Directory -Force $saida, $refs | Out-Null
$exe = Join-Path $saida 'Editor FM27.exe'
$teste = Join-Path $refs 'TesteApp.exe'
$check = Join-Path $saida 'check-app.md'
function Write-Check([string]$texto) { [IO.File]::WriteAllText($check, $texto + "`r`n", (New-Object Text.UTF8Encoding $false)) }
try { if (Test-Path $exe) { Remove-Item $exe } } catch { Write-Output 'Feche o app antes.'; exit 1 }

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$fontes = @('Memoria', 'Mercado', 'Contrato', 'Transferencia', 'Fornada', 'Busca', 'Analise', 'Mapas', 'ContaCA', 'Rotulos', 'Conferencia', 'Reforcos', 'Duelo', 'Copia' | ForEach-Object { Join-Path $raiz "mod\$_.cs" })
$fontes += 'Canal', 'Leitor', 'Paineis', 'Elenco', 'Guardados', 'Album', 'Copias', 'Refazer', 'Vistos', 'Procura', 'Edicao', 'Treinos', 'Fornadas', 'Fotos', 'Servidor' | ForEach-Object { Join-Path $raiz "app\$_.cs" }
$opcoes = @('/nologo', '/unsafe+', '/optimize+', '/nowarn:649', '/codepage:65001', '/platform:x64', '/r:System.Web.Extensions.dll', '/r:System.Windows.Forms.dll', '/r:System.Core.dll')
$opcoes += Get-ChildItem (Join-Path $raiz 'app\tela') -File | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }
$texto = @(& $csc $opcoes /target:winexe "/win32icon:$(Join-Path $raiz 'app\icone.ico')" "/out:$exe" $fontes (Join-Path $raiz 'app\Programa.cs'))
$codigo = $LASTEXITCODE
$texto += & $csc $opcoes "/out:$teste" $fontes (Join-Path $PSScriptRoot 'TesteApp.cs')
if ($LASTEXITCODE -ne 0) { $codigo = 1 }
if ($codigo -eq 0) { $texto += & $teste (Join-Path $raiz 'stages\01_mapear\output'); $codigo = $LASTEXITCODE }
$texto | Write-Output
if ($codigo -eq 0) { Write-Check 'pass'; Write-Output "OK: $exe"; exit 0 }
Write-Check "fail: erro de compilacao ou de teste`r`n`r`n$($texto -join "`r`n")"
exit 1