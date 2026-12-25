# Poe o mod no FM, e o BepInEx se faltar. Com -Remover, tira so o mod. Vai no pacote, na pasta mod. Nao baixa nada e nao mexe em save.
# Fala portugues ou ingles, conforme o Windows; -Idioma pt ou en escolhe.
param([string]$Jogo, [switch]$Remover, [switch]$SemPergunta, [string]$Idioma = (Get-UICulture).TwoLetterISOLanguageName)
$ErrorActionPreference = 'Stop'
$pacote = Split-Path $PSScriptRoot -Parent
$mapas = Join-Path $pacote 'medidor\stages\01_mapear\output'

function Get-Texto([string]$pt, [string]$en) { if ($Idioma -eq 'pt') { $pt } else { $en } }
function Write-Texto([string]$pt, [string]$en) { Write-Host (Get-Texto $pt $en) }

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
        if ($ocupados.Count) { return (Get-Texto 'Já existe na pasta do FM: ' 'Already in the FM folder: ') + (@($ocupados | Select-Object -First 3 | ForEach-Object { $_.FullName }) -join ', ') }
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

if (Get-Process fm -ErrorAction Ignore) { Write-Texto 'O Football Manager está aberto. Feche e tente de novo.' 'Football Manager is open. Close it and try again.'; exit 1 }
if (-not $Jogo) { $Jogo = Get-PastaDoFM }
if (-not $Jogo -and -not $SemPergunta) { $Jogo = (Read-Host (Get-Texto 'Não achei o FM27 na Steam. Cole aqui a pasta dele (a que tem o fm.exe)' "I couldn't find FM27 on Steam. Paste its folder here (the one with fm.exe)")).Trim('" ') }
if (-not $Jogo -or -not (Test-Path -LiteralPath (Join-Path $Jogo 'fm.exe'))) { Write-Texto 'Não achei o fm.exe nessa pasta. Nada foi instalado.' 'I couldn''t find fm.exe in that folder. Nothing was installed.'; exit 1 }
Write-Host "FM27: $Jogo"
$destino = Join-Path $Jogo 'BepInEx\plugins\EditorInGame'

if ($Remover) {
    if (-not (Test-Path -LiteralPath $destino)) { Write-Texto 'O mod não estava instalado.' 'The mod wasn''t installed.'; exit 0 }
    Get-ChildItem -LiteralPath $destino -File | Where-Object { $_.Name -eq 'EditorInGame.dll' -or $_.Name -like 'mapa*.json' } | Remove-Item
    if (-not (Get-ChildItem -LiteralPath $destino)) { Remove-Item -LiteralPath $destino }
    Write-Texto 'Mod removido. Os seus saves e as cópias deles continuam onde estavam. O BepInEx também fica, porque outros mods podem usar.' 'Mod removed. Your saves and their backups are still where they were. BepInEx also stays, because other mods may use it.'
    exit 0
}

$novo = -not (Test-Path -LiteralPath (Join-Path $Jogo 'BepInEx\core\BepInEx.Unity.IL2CPP.dll'))
try {
    if ($novo) {
        Write-Texto 'O FM ainda não tem o BepInEx, que carrega os mods. Instalando...' 'FM doesn''t have BepInEx, which loads the mods, yet. Installing...'
        $problema = Install-BepInEx (Join-Path $PSScriptRoot 'bepinex.zip') $Jogo
        if ($problema) {
            Write-Host "$problema."
            Write-Texto 'Parece haver outro carregador de mods, ou um BepInEx de outro tipo. Não mexi nele, e nada foi instalado. Veja "Se algo não funcionar" no LEIA-ME.txt.' 'There seems to be another mod loader, or another kind of BepInEx. I didn''t touch it, and nothing was installed. See "If something doesn''t work" in README.txt.'
            exit 1
        }
        Write-Texto 'BepInEx instalado.' 'BepInEx installed.'
    } else { Write-Texto 'O BepInEx já estava no FM. Não mexi nele.' 'BepInEx was already in FM. I didn''t touch it.' }
    New-Item -ItemType Directory -Force $destino | Out-Null
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'EditorInGame.dll') -Destination $destino -Force
    $versao = Get-VersaoDoFM $Jogo
    $servem = @(Get-ChildItem -LiteralPath $mapas -Filter 'mapa*.json' | Where-Object { (Get-VersaoDoMapa $_.FullName) -eq $versao })
    foreach ($m in $servem) { Copy-Item -LiteralPath $m.FullName -Destination $destino -Force }
} catch [UnauthorizedAccessException] {
    Write-Texto 'O Windows não deixou gravar na pasta do FM. Clique com o botão direito no "Instalar - Install.cmd" e escolha Executar como administrador.' 'Windows didn''t allow writing to the FM folder. Right-click "Instalar - Install.cmd" and choose Run as administrator.'
    exit 1
} catch {
    Write-Host ((Get-Texto 'Não deu para instalar: ' "Couldn't install: ") + $_.Exception.Message)
    exit 1
}
Write-Texto 'Mod instalado.' 'Mod installed.'
if ($novo) { Write-Texto 'Na primeira vez o FM demora mais para abrir e precisa de internet. Uma janela preta abre junto com o jogo: é do BepInEx, não a feche.' 'The first time, FM takes longer to open and needs an internet connection. A black window opens with the game: it belongs to BepInEx, don''t close it.' }
if ($servem.Count) { Write-Texto "Os $($servem.Count) mapas são da sua versão do FM. Abra o FM, carregue um save e abra o Editor FM27.exe." "All $($servem.Count) maps are for your FM version. Open FM, load a save and open Editor FM27.exe." }
else { Write-Texto 'O seu FM é de outra versão, e os mapas deste pacote não servem para ele. Abra o FM, carregue um save e, no app, vá em Conexão e clique em Refazer o que falta. Até lá o app não edita.' 'Your FM is a different version, and the maps in this package don''t work with it. Open FM, load a save and, in the app, go to Connection and click Rebuild what is missing. Until then the app doesn''t edit.' }