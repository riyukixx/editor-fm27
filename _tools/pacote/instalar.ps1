# Poe o mod no FM, e o BepInEx se faltar. Com -Remover, tira so o mod. Vai no pacote, na pasta mod. Nao baixa nada e nao mexe em save.
param([string]$Jogo, [switch]$Remover, [switch]$SemPergunta)
$ErrorActionPreference = 'Stop'
$pacote = Split-Path $PSScriptRoot -Parent
$mapas = Join-Path $pacote 'medidor\stages\01_mapear\output'

function Get-PastaDoFM {
    $steam = @((Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction Ignore).SteamPath, (Get-ItemProperty 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam' -ErrorAction Ignore).InstallPath) | Where-Object { $_ } | Select-Object -Unique
    $bibliotecas = @($steam)
    foreach ($s in $steam) {
        $lista = Join-Path $s 'steamapps\libraryfolders.vdf'
        if (Test-Path -LiteralPath $lista) { foreach ($m in [regex]::Matches([IO.File]::ReadAllText($lista), '"path"\s+"([^"]+)"')) { $bibliotecas += $m.Groups[1].Value.Replace('\\', '\') } }
    }
    foreach ($b in $bibliotecas) {
        $p = [IO.Path]::Combine($b.Replace('/', '\'), 'steamapps\common\Football Manager 27')
        if (Test-Path -LiteralPath (Join-Path $p 'fm.exe')) { return $p }
    }
}

# A mesma identificacao que o mod usa: a data gravada na game_plugin.dll e o tamanho dela.
function Get-VersaoDoFM([string]$pasta) {
    $a = Get-ChildItem -LiteralPath $pasta -Recurse -Filter 'game_plugin.dll' -File | Select-Object -First 1
    if (-not $a) { return '' }
    $f = New-Object IO.BinaryReader ([IO.File]::OpenRead($a.FullName))
    try {
        $f.BaseStream.Position = 0x3C
        $f.BaseStream.Position = $f.ReadInt32() + 8
        return 'gp-{0:x8}-{1}' -f $f.ReadUInt32(), $a.Length
    } finally { $f.Close() }
}

function Get-VersaoDoMapa([string]$arquivo) { return [regex]::Match([IO.File]::ReadAllText($arquivo), '"build"\s*:\s*"([^"]+)"').Groups[1].Value }

# Extrai o BepInEx na pasta do FM. Nao troca nenhum arquivo que ja esteja la, e se parar no meio tira o que pos.
function Install-BepInEx([string]$zip, [string]$pasta) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $z = [IO.Compression.ZipFile]::OpenRead($zip)
    $postos = New-Object Collections.Generic.List[string]
    try {
        # O changelog.txt e so a lista de novidades dele; nao precisa ir para o jogo.
        $itens = @($z.Entries | Where-Object { $_.Name -and $_.FullName -ne 'changelog.txt' })
        $ocupados = @($itens | Where-Object { Test-Path -LiteralPath (Join-Path $pasta $_.FullName) })
        if ($ocupados.Count) { return "Já existe na pasta do FM: $((@($ocupados | Select-Object -First 3 | ForEach-Object { $_.FullName })) -join ', ')" }
        foreach ($i in $itens) {
            $para = Join-Path $pasta $i.FullName
            New-Item -ItemType Directory -Force (Split-Path $para -Parent) | Out-Null
            $postos.Add($para)
            [IO.Compression.ZipFileExtensions]::ExtractToFile($i, $para)
        }
        return ''
    } catch {
        foreach ($a in $postos) { if (Test-Path -LiteralPath $a) { Remove-Item -LiteralPath $a -Force } }
        throw
    } finally { $z.Dispose() }
}

if (Get-Process fm -ErrorAction Ignore) { Write-Host 'O Football Manager está aberto. Feche e tente de novo.'; exit 1 }
if (-not $Jogo) { $Jogo = Get-PastaDoFM }
if (-not $Jogo -and -not $SemPergunta) { $Jogo = (Read-Host 'Não achei o FM27 na Steam. Cole aqui a pasta dele (a que tem o fm.exe)').Trim('" ') }
if (-not $Jogo -or -not (Test-Path -LiteralPath (Join-Path $Jogo 'fm.exe'))) { Write-Host 'Não achei o fm.exe nessa pasta. Nada foi instalado.'; exit 1 }
Write-Host "FM27: $Jogo"
$destino = Join-Path $Jogo 'BepInEx\plugins\EditorInGame'

if ($Remover) {
    if (-not (Test-Path -LiteralPath $destino)) { Write-Host 'O mod não estava instalado.'; exit 0 }
    Get-ChildItem -LiteralPath $destino -File | Where-Object { $_.Name -eq 'EditorInGame.dll' -or $_.Name -like 'mapa*.json' } | Remove-Item
    if (-not (Get-ChildItem -LiteralPath $destino)) { Remove-Item -LiteralPath $destino }
    Write-Host 'Mod removido. Os seus saves e as cópias deles continuam onde estavam. O BepInEx também fica, porque outros mods podem usar.'
    exit 0
}

$novo = -not (Test-Path -LiteralPath (Join-Path $Jogo 'BepInEx\core\BepInEx.Unity.IL2CPP.dll'))
try {
    if ($novo) {
        Write-Host 'O FM ainda não tem o BepInEx, que carrega os mods. Instalando...'
        $problema = Install-BepInEx (Join-Path $PSScriptRoot 'bepinex.zip') $Jogo
        if ($problema) {
            Write-Host "$problema."
            Write-Host 'Parece haver outro carregador de mods, ou um BepInEx de outro tipo. Não mexi nele, e nada foi instalado. Veja "Se algo não funcionar" no LEIA-ME.txt.'
            exit 1
        }
        Write-Host 'BepInEx instalado.'
    } else { Write-Host 'O BepInEx já estava no FM. Não mexi nele.' }
    New-Item -ItemType Directory -Force $destino | Out-Null
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'EditorInGame.dll') -Destination $destino -Force
    $versao = Get-VersaoDoFM $Jogo
    $servem = @(Get-ChildItem -LiteralPath $mapas -Filter 'mapa*.json' | Where-Object { (Get-VersaoDoMapa $_.FullName) -eq $versao })
    foreach ($m in $servem) { Copy-Item -LiteralPath $m.FullName -Destination $destino -Force }
} catch [UnauthorizedAccessException] {
    Write-Host 'O Windows não deixou gravar na pasta do FM. Clique com o botão direito no "Instalar o mod.cmd" e escolha Executar como administrador.'
    exit 1
} catch {
    Write-Host "Não deu para instalar: $($_.Exception.Message)"
    exit 1
}
Write-Host 'Mod instalado.'
if ($novo) { Write-Host 'Na primeira vez o FM demora mais para abrir e precisa de internet. Uma janela preta abre junto com o jogo: é do BepInEx, não a feche.' }
if ($servem.Count) { Write-Host "Os $($servem.Count) mapas são da sua versão do FM. Abra o FM, carregue um save e abra o Editor FM27.exe." }
else { Write-Host 'O seu FM é de outra versão, e os mapas deste pacote não servem para ele. Abra o FM, carregue um save e, no app, vá em Conexão e clique em Refazer o que falta. Até lá o app não edita.' }