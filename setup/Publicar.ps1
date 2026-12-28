# Publicação completa do Slinky Finance (ver docs/ARQUITETURA.MD > Publicação).
# Uso: powershell -File setup/Publicar.ps1 -Versao 3.4.4 [-Resumo "texto das notas"]
# Requisitos: worktree da main com árvore limpa; .NET SDK; Inno Setup 6;
# credencial GitHub no Git Credential Manager.

param(
    [Parameter(Mandatory = $true)]
    [string]$Versao,
    [string]$Resumo = "Correções e melhorias de interface."
)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
Set-Location $raiz

function Passo($mensagem) { Write-Host "`n=== $mensagem ===" -ForegroundColor Cyan }

if ($Versao -notmatch '^\d+\.\d+\.\d+$') { throw "Versão inválida: '$Versao' (esperado X.Y.Z)" }

Passo "Estado do repositório"
$branch = git rev-parse --abbrev-ref HEAD
if ($branch -ne 'main') { throw "Publicar a partir da branch main (atual: $branch)." }
$pendencias = git status --porcelain
if ($pendencias) { throw "Árvore com mudanças não commitadas:`n$pendencias" }
git pull --ff-only origin main | Write-Host

Passo "Bump de versão para $Versao"
$csproj = "$raiz\src\SlinkyFinance\SlinkyFinance.csproj"
$csprojAvalonia = "$raiz\src\SlinkyFinance.Avalonia\SlinkyFinance.Avalonia.csproj"
$iss = "$raiz\setup\SlinkyFinance.iss"
function Definir-Versao($caminho) {
    $conteudo = [System.IO.File]::ReadAllText($caminho)
    $novo = $conteudo -replace '<Version>[^<]+</Version>', "<Version>$Versao</Version>"
    [System.IO.File]::WriteAllText($caminho, $novo, (New-Object System.Text.UTF8Encoding($false)))
}
Definir-Versao $csproj
Definir-Versao $csprojAvalonia
$issTexto = [System.IO.File]::ReadAllText($iss) -replace '#define VersaoApp "[^"]+"', "#define VersaoApp `"$Versao`""
[System.IO.File]::WriteAllText($iss, $issTexto, (New-Object System.Text.UTF8Encoding($false)))
$manifest = "$raiz\src\SlinkyFinance\app.manifest"
# apenas o assemblyIdentity: o -replace troca TODAS as ocorrências e o
# manifest tem version="1.0" na declaração XML e no manifestVersion — trocar
# esses quebra o manifest e o exe não inicia (bug da 3.4.5)
$versaoManifest = '${1}' + $Versao + '.0${2}'
$manifestTexto = [System.IO.File]::ReadAllText($manifest) -replace '(<assemblyIdentity[^>]*version=")[0-9.]+(")', $versaoManifest
[System.IO.File]::WriteAllText($manifest, $manifestTexto, (New-Object System.Text.UTF8Encoding($false)))
git add $csproj $csprojAvalonia $iss $manifest
if (git status --porcelain -- $csproj $csprojAvalonia $iss $manifest) {
    git commit -m "Bump version to $Versao"
} else {
    Write-Host "versão já está em $Versao (nada a commitar)"
}

Passo "Build Release e testes unitários"
dotnet build SlinkyFinance.slnx -c Release
if ($LASTEXITCODE -ne 0) { throw "build falhou" }
dotnet test tests/SlinkyFinance.Tests -c Release --no-build
if ($LASTEXITCODE -ne 0) { throw "testes unitários falharam" }

Passo "Publicando executável e gerando instalador"
dotnet publish src/SlinkyFinance -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:PublishReadyToRun=true `
    -p:IncludeNativeLibrariesForSelfExtract=true -o dist
if ($LASTEXITCODE -ne 0) { throw "publish falhou" }

# validação que faltava na 3.4.5: o exe publicado tem que INICIAR — um
# manifest/encoding corrompido falha no Start-Process (erro SxS) e a release
# é abortada antes de empacotar um executável morto
Passo "Validando que o executável inicia"
$dbValidacao = Join-Path $env:TEMP ("slinky-release-" + [guid]::NewGuid().ToString('N') + ".db")
$env:SLINKYFINANCE_DB_PATH = $dbValidacao
try {
    $proc = Start-Process -FilePath "$raiz\dist\SlinkyFinance.exe" -PassThru
    Start-Sleep -Seconds 15   # primeira execução extrai nativas (single-file)
    if (-not $proc.HasExited) {
        Stop-Process -Id $proc.Id -Force
        Write-Host "exe iniciou e permaneceu vivo — SxS/manifest OK"
    }
    elseif ($proc.ExitCode -in 0, 1) {
        # exit 1 = segunda instância (mutex) — o importante é que o PROCESSO
        # criou-se com sucesso; falha SxS nem chega a criar processo
        Write-Host "exe encerrou limpo (instância única ativa) — SxS/manifest OK"
    }
    else {
        throw "exe publicado saiu com código inesperado $($proc.ExitCode) — release abortada"
    }
}
finally {
    Remove-Item Env:SLINKYFINANCE_DB_PATH -ErrorAction SilentlyContinue
    Remove-Item $dbValidacao -ErrorAction SilentlyContinue
}

$iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
if (-not (Test-Path $iscc)) { throw "ISCC não encontrado: $iscc" }
& $iscc "$raiz\setup\SlinkyFinance.iss"
if ($LASTEXITCODE -ne 0) { throw "Inno Setup falhou" }

$caminhoSetup = "$raiz\setup\Output\SlinkyFinance-Setup-$Versao.exe"
if (-not (Test-Path $caminhoSetup)) { throw "instalador não gerado: $caminhoSetup" }
$hashExe = (Get-FileHash "$raiz\dist\SlinkyFinance.exe" -Algorithm SHA256).Hash.ToLower()
$hashSetup = (Get-FileHash $caminhoSetup -Algorithm SHA256).Hash.ToLower()
Write-Host "SHA-256 do instalador: $hashSetup"

Passo "Push do main"
git push origin main
if ($LASTEXITCODE -ne 0) { throw "push falhou" }

Passo "Criando release $Versao no GitHub"
$entrada = "protocol=https`nhost=github.com`n`n"
$cr = $entrada | git credential fill 2>$null
$token = ($cr | Where-Object { $_ -like 'password=*' }) -replace '^password=', ''
if (-not $token) { throw "credencial GitHub não encontrada no Git Credential Manager" }

$crlf = [char]96  # backtick: as notas precisam do formato `arquivo`: `hash` que o app parseia
$notas = @"
# Slinky Finance $Versao

$Resumo

## Atualização da sua cópia antiga

O aplicativo verifica atualização 1x por dia e se atualiza sozinho. Se preferir, baixe e execute este instalador por cima — seus dados em %APPDATA%\SlinkyFinance são preservados.

## Verificação de integridade

SHA-256 do ${crlf}SlinkyFinance.exe${crlf}: ${crlf}$hashExe${crlf}
SHA-256 do ${crlf}SlinkyFinance-Setup-$Versao.exe${crlf}: ${crlf}$hashSetup${crlf}
"@

$corpo = @{
    tag_name         = $Versao
    target_commitish = 'main'
    name             = "Slinky Finance $Versao"
    body             = $notas
} | ConvertTo-Json

$arquivoCorpo = Join-Path $env:TEMP "slinky-release-$Versao.json"
[System.IO.File]::WriteAllText($arquivoCorpo, $corpo)

$resposta = curl.exe -s --max-time 30 -X POST `
    -H "Authorization: token $token" -H "Accept: application/vnd.github+json" `
    --data-binary "@$arquivoCorpo" `
    "https://api.github.com/repos/AlessandroCoranFilho123/slinky-finance/releases"
$release = $resposta | ConvertFrom-Json
if (-not $release.id) { throw "falha ao criar release: $resposta" }
Remove-Item $arquivoCorpo -ErrorAction SilentlyContinue
Write-Host "release criada: id $($release.id), tag $($release.tag_name)"

Passo "Enviando instalador como asset"
$urlUpload = $release.upload_url -replace '\{\?.*$', ''
$envio = curl.exe -s --max-time 600 -X POST `
    -H "Authorization: token $token" -H "Content-Type: application/octet-stream" `
    --data-binary "@$caminhoSetup" "$urlUpload`?name=SlinkyFinance-Setup-$Versao.exe"
$asset = $envio | ConvertFrom-Json
if ($asset.state -ne 'uploaded') { throw "falha no upload do asset: $envio" }
Write-Host "asset enviado: $($asset.name) ($($asset.size) bytes)"

Passo "Verificação ponta a ponta"
$latest = curl.exe -s --max-time 30 `
    -H "Authorization: token $token" -H "Accept: application/vnd.github+json" `
    "https://api.github.com/repos/AlessandroCoranFilho123/slinky-finance/releases/latest" | ConvertFrom-Json
if ($latest.tag_name -ne $Versao) { throw "releases/latest aponta para $($latest.tag_name), não $Versao" }
if (-not ($latest.assets | Where-Object { $_.name -eq "SlinkyFinance-Setup-$Versao.exe" })) {
    throw "asset não encontrado em releases/latest"
}
if ($latest.body -notmatch 'SlinkyFinance-Setup[^`]*`: `([0-9a-f]{64})' -or $Matches[1] -ne $hashSetup) {
    throw "hash das notas não confere com o publicado"
}

$baixado = Join-Path $env:TEMP "SlinkyFinance-Setup-$Versao-verificacao.exe"
curl.exe -sL --max-time 600 -o $baixado `
    "https://github.com/AlessandroCoranFilho123/slinky-finance/releases/download/$Versao/SlinkyFinance-Setup-$Versao.exe"
$hashBaixado = (Get-FileHash $baixado -Algorithm SHA256).Hash.ToLower()
Remove-Item $baixado -ErrorAction SilentlyContinue
if ($hashBaixado -ne $hashSetup) { throw "SHA-256 do asset baixado difere do publicado" }

Write-Host "`n>>> Release $Versao publicada e verificada: $($latest.html_url)" -ForegroundColor Green
Write-Host ">>> O aplicativo entrega a atualização automaticamente na próxima checagem diária." -ForegroundColor Green
