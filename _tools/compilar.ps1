# Compila mod\*.cs com o csc.exe do Windows. Nao altera a pasta do jogo.
param([string]$Jogo = 'C:\Program Files (x86)\Steam\steamapps\common\Football Manager 27')
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$saida = Join-Path $raiz 'stages\02_implementar\output'
$refs = Join-Path $raiz '.build'
New-Item -ItemType Directory -Force $saida, $refs | Out-Null
$check = Join-Path $saida 'check.md'
$dll = Join-Path $saida 'EditorInGame.dll'
if (Test-Path $dll) { Remove-Item $dll }

function Write-Check([string]$texto) { [IO.File]::WriteAllText($check, $texto + "`r`n", (New-Object Text.UTF8Encoding $false)) }

$interop = Join-Path $Jogo 'BepInEx\interop'
$core = Join-Path $Jogo 'BepInEx\core'
if (-not (Test-Path $interop)) { Write-Check "fail: nao achei $interop"; Write-Output "Nao achei $interop"; exit 1 }

# O csc.exe nao le estas bibliotecas como o BepInEx as gera; regravar com o Mono.Cecil resolve.
$copias = foreach ($nome in 'UnityEngine.CoreModule', 'UnityEngine.UIElementsModule') {
    $origem = Join-Path $interop "$nome.dll"
    $copia = Join-Path $refs "$nome.dll"
    if (-not (Test-Path $copia) -or (Get-Item $copia).LastWriteTime -lt (Get-Item $origem).LastWriteTime) {
        Add-Type -Path (Join-Path $core 'Mono.Cecil.dll')
        $res = New-Object Mono.Cecil.DefaultAssemblyResolver
        $interop, $core, (Join-Path $Jogo 'dotnet') | ForEach-Object { $res.AddSearchDirectory($_) }
        $rp = New-Object Mono.Cecil.ReaderParameters
        $rp.AssemblyResolver = $res
        $m = [Mono.Cecil.ModuleDefinition]::ReadModule($origem, $rp)
        foreach ($t in $m.GetTypes()) {
            foreach ($x in $t.Methods) {
                if ($x.HasBody) {
                    $x.Body = New-Object Mono.Cecil.Cil.MethodBody $x
                    $il = $x.Body.GetILProcessor()
                    $il.Append($il.Create([Mono.Cecil.Cil.OpCodes]::Ldnull))
                    $il.Append($il.Create([Mono.Cecil.Cil.OpCodes]::Throw))
                }
            }
        }
        $m.Write($copia)
    }
    $copia
}

$lista = @(Get-ChildItem (Join-Path $Jogo 'dotnet') -Filter *.dll |
    Where-Object { $_.Name -match '^(System|mscorlib|netstandard)' -and $_.Name -notmatch 'Native' } |
    ForEach-Object { $_.FullName })
$lista += 'BepInEx.Core', 'BepInEx.Unity.IL2CPP', 'Il2CppInterop.Runtime', 'Il2CppInterop.Common' |
    ForEach-Object { Join-Path $core "$_.dll" }
$lista += 'Il2Cppmscorlib', 'UnityEngine.IMGUIModule', 'Unity.InputSystem', 'SI.Core', 'SI.Bindable', 'SI.Interop', 'SI.Bindable.Reference.Core', 'FM.UI', 'FM.GamePlugin' |
    ForEach-Object { Join-Path $interop "$_.dll" }
$lista += $copias

$opcoes = @('/nologo', '/nostdlib+', '/unsafe+', '/optimize+', '/nowarn:1701,1702', '/codepage:65001', '/target:library')
$opcoes += $lista | ForEach-Object { "/r:`"$_`"" }
# A Varredura.cs e so do coletor externo, mais abaixo.
$fontes = Get-ChildItem (Join-Path $raiz 'mod') -Filter *.cs | Where-Object { $_.Name -ne 'Varredura.cs' }

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$texto = @()
$codigo = 0
$rsp = Join-Path $refs 'compilar.rsp'
[IO.File]::WriteAllLines($rsp, [string[]]($opcoes + "/out:`"$dll`"" + ($fontes | ForEach-Object { "`"$($_.FullName)`"" })), (New-Object Text.UTF8Encoding $true))
$texto += & $csc /noconfig "@$rsp"
if ($LASTEXITCODE -ne 0) { $codigo = 1 }
# Coletor externo: um programa comum do Windows.
$texto += & $csc /nologo /unsafe+ /optimize+ /platform:x64 "/out:$(Join-Path $refs 'Coletar.exe')" (Join-Path $raiz 'mod\Varredura.cs') (Join-Path $PSScriptRoot 'Coletar.cs')
if ($LASTEXITCODE -ne 0) { $codigo = 1 }
$texto += & $csc /nologo /unsafe+ /optimize+ /nowarn:649 /codepage:65001 /platform:x64 "/out:$(Join-Path $refs 'Despejar.exe')" (Join-Path $raiz 'mod\Memoria.cs') (Join-Path $raiz 'mod\Mercado.cs') (Join-Path $raiz 'mod\Transferencia.cs') (Join-Path $raiz 'mod\Fornada.cs') (Join-Path $raiz 'mod\Busca.cs') (Join-Path $PSScriptRoot 'Despejar.cs')
if ($LASTEXITCODE -ne 0) { $codigo = 1 }
$teste = Join-Path $refs 'TesteMemoria.exe'
$texto += & $csc /nologo /unsafe+ /optimize+ /codepage:65001 /platform:x64 "/out:$teste" (Join-Path $raiz 'mod\Memoria.cs') (Join-Path $raiz 'mod\Mercado.cs') (Join-Path $raiz 'mod\Contrato.cs') (Join-Path $raiz 'mod\Transferencia.cs') (Join-Path $raiz 'mod\Fornada.cs') (Join-Path $raiz 'mod\Busca.cs') (Join-Path $PSScriptRoot 'TesteMemoria.cs')
if ($LASTEXITCODE -ne 0) { $codigo = 1 }
$testeAnalise = Join-Path $refs 'TesteAnalise.exe'
$texto += & $csc /nologo /optimize+ /codepage:65001 "/out:$testeAnalise" (Join-Path $raiz 'mod\Analise.cs') (Join-Path $PSScriptRoot 'TesteAnalise.cs')
if ($LASTEXITCODE -ne 0) { $codigo = 1 }
$testeBusca = Join-Path $refs 'TesteBusca.exe'
$texto += & $csc /nologo /optimize+ /nowarn:649 /codepage:65001 "/out:$testeBusca" (Join-Path $raiz 'mod\Busca.cs') (Join-Path $PSScriptRoot 'TesteBusca.cs')
if ($LASTEXITCODE -ne 0) { $codigo = 1 }
$testeReforcos = Join-Path $refs 'TesteReforcos.exe'
$texto += & $csc /nologo /unsafe+ /optimize+ /nowarn:649 /codepage:65001 /platform:x64 "/out:$testeReforcos" (Join-Path $raiz 'mod\Reforcos.cs') (Join-Path $raiz 'mod\Memoria.cs') (Join-Path $raiz 'mod\Mercado.cs') (Join-Path $raiz 'mod\Transferencia.cs') (Join-Path $raiz 'mod\Fornada.cs') (Join-Path $raiz 'mod\Busca.cs') (Join-Path $PSScriptRoot 'TesteReforcos.cs')
if ($LASTEXITCODE -ne 0) { $codigo = 1 }
$testeDuelo = Join-Path $refs 'TesteDuelo.exe'
$texto += & $csc /nologo /optimize+ /nowarn:649 /codepage:65001 "/out:$testeDuelo" (Join-Path $raiz 'mod\Duelo.cs') (Join-Path $raiz 'mod\Analise.cs') (Join-Path $PSScriptRoot 'TesteDuelo.cs')
if ($LASTEXITCODE -ne 0) { $codigo = 1 }
$testeTravas = Join-Path $refs 'TesteConferencia.exe'
$texto += & $csc /nologo /unsafe+ /optimize+ /nowarn:649 /codepage:65001 /platform:x64 "/out:$testeTravas" ($('Conferencia', 'Rotulos', 'Memoria', 'Mercado', 'Contrato', 'Transferencia', 'Fornada', 'Busca') | ForEach-Object { Join-Path $raiz "mod\$_.cs" }) (Join-Path $PSScriptRoot 'TesteConferencia.cs')
if ($LASTEXITCODE -ne 0) { $codigo = 1 }
$testeCA = Join-Path $refs 'TesteCA.exe'
$texto += & $csc /nologo /optimize+ /codepage:65001 "/out:$testeCA" (Join-Path $raiz 'mod\ContaCA.cs') (Join-Path $PSScriptRoot 'TesteCA.cs')
if ($LASTEXITCODE -ne 0) { $codigo = 1 }
$testeCopia = Join-Path $refs 'TesteCopia.exe'
$texto += & $csc /nologo /optimize+ /codepage:65001 "/out:$testeCopia" (Join-Path $raiz 'mod\Copia.cs') (Join-Path $PSScriptRoot 'TesteCopia.cs')
if ($LASTEXITCODE -ne 0) { $codigo = 1 }
if ($codigo -eq 0) {
    $texto += & $testeBusca
    if ($LASTEXITCODE -ne 0) { $codigo = 1 }
    $texto += & $testeReforcos
    if ($LASTEXITCODE -ne 0) { $codigo = 1 }
    $texto += & $testeDuelo
    if ($LASTEXITCODE -ne 0) { $codigo = 1 }
    $texto += & $testeCA (Join-Path $raiz 'stages\01_mapear\output\mapa-ca.json')
    if ($LASTEXITCODE -ne 0) { $codigo = 1 }
    $texto += & $testeTravas
    if ($LASTEXITCODE -ne 0) { $codigo = 1 }
    $texto += & $testeCopia
    if ($LASTEXITCODE -ne 0) { $codigo = 1 }
    $texto += & $testeAnalise
    if ($LASTEXITCODE -ne 0) { $codigo = 1 }
    $texto += & $teste (Join-Path $raiz 'stages\01_mapear\output\mapa.json') (Join-Path $raiz 'stages\01_mapear\output\mapa-clube.json')
    if ($LASTEXITCODE -ne 0) { $codigo = 1 }
}
$texto | Write-Output
if ($codigo -eq 0 -and (Test-Path $dll)) { Write-Check 'pass'; Write-Output "OK: $saida"; exit 0 }
Write-Check "fail: erro de compilacao ou de teste`r`n`r`n$($texto -join "`r`n")"
exit 1
