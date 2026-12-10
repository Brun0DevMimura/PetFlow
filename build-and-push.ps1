# Script para Buildar e Enviar Imagens Docker do PetFlow para o Docker Hub
# Executar este script na raiz do projeto (onde fica a Solution PetFlow.sln)

$ErrorActionPreference = "Stop"

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "         PetFlow - Docker Build & Push Tool            " -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

# 1. Obter nome de usuário do Docker Hub
$DefaultUser = "brunodevmimura"
$DockerUser = Read-Host "Digite seu nome de usuário do Docker Hub (Pressione Enter para '$DefaultUser')"
if ([string]::IsNullOrWhiteSpace($DockerUser)) {
    $DockerUser = $DefaultUser
}

# 2. Obter a tag da imagem (obrigatório para controle de versão e rollback seguro)
do {
    $ImageTag = Read-Host "Digite a tag da imagem (ex: v1.0.0, v13, v2026.1) [Obrigatório]"
    if ([string]::IsNullOrWhiteSpace($ImageTag)) {
        Write-Host "A tag da imagem é obrigatória para garantir versionamento e permitir rollback seguro." -ForegroundColor Yellow
    }
} while ([string]::IsNullOrWhiteSpace($ImageTag))

# 3. Perguntar qual imagem/serviço deseja buildar
Write-Host "`nEscolha qual imagem deseja buildar e publicar:" -ForegroundColor Cyan
Write-Host "  1) Ambas (API + Blazor Web) [Padrão]"
Write-Host "  2) Apenas API (petflow-api)"
Write-Host "  3) Apenas Blazor Web (petflow-web)"
$ServiceChoice = Read-Host "Selecione a opção (1/2/3) [Enter para 1]"
if ([string]::IsNullOrWhiteSpace($ServiceChoice)) {
    $ServiceChoice = "1"
}

# 4. Perguntar se deseja fazer login no Docker Hub
$DoLogin = Read-Host "`nDeseja realizar o login no Docker Hub agora? (S/N) (Enter para N)"
if ($DoLogin -eq "S" -or $DoLogin -eq "s") {
    Write-Host "Efetuando docker login..." -ForegroundColor Yellow
    docker login
}

# Definindo nomes das imagens com a tag informada (sem :latest por padrão)
$ApiImage = "${DockerUser}/petflow-api:${ImageTag}"
$WebImage = "${DockerUser}/petflow-web:${ImageTag}"

Write-Host "`n----------------------------------------------------------" -ForegroundColor Cyan
Write-Host "Resumo da Operação:" -ForegroundColor Cyan
Write-Host "  Usuário: $DockerUser"
Write-Host "  Tag:     $ImageTag"
if ($ServiceChoice -eq "1" -or $ServiceChoice -eq "2") {
    Write-Host "  -> API: $ApiImage"
}
if ($ServiceChoice -eq "1" -or $ServiceChoice -eq "3") {
    Write-Host "  -> WEB: $WebImage"
}
Write-Host "----------------------------------------------------------`n" -ForegroundColor Cyan

# Execução dos builds e pushes
if ($ServiceChoice -eq "1" -or $ServiceChoice -eq "2") {
    Write-Host "[Build] Construindo imagem PetFlow.Api ($ApiImage)..." -ForegroundColor Yellow
    docker build -t $ApiImage -f src/PetFlow.Api/Dockerfile .

    Write-Host "[Push] Enviando imagem PetFlow.Api para o Docker Hub..." -ForegroundColor Yellow
    docker push $ApiImage
}

if ($ServiceChoice -eq "1" -or $ServiceChoice -eq "3") {
    Write-Host "[Build] Construindo imagem PetFlow.Blazor ($WebImage)..." -ForegroundColor Yellow
    docker build -t $WebImage -f src/PetFlow.Blazor/Dockerfile .

    Write-Host "[Push] Enviando imagem PetFlow.Blazor para o Docker Hub..." -ForegroundColor Yellow
    docker push $WebImage
}

Write-Host "`n==========================================================" -ForegroundColor Green
Write-Host " Sucesso! Imagens publicadas no Docker Hub com a tag '$ImageTag':" -ForegroundColor Green
if ($ServiceChoice -eq "1" -or $ServiceChoice -eq "2") {
    Write-Host "   - API: $ApiImage" -ForegroundColor Green
}
if ($ServiceChoice -eq "1" -or $ServiceChoice -eq "3") {
    Write-Host "   - WEB: $WebImage" -ForegroundColor Green
}
Write-Host "==========================================================" -ForegroundColor Green
Write-Host "Para deploy ou rollback no EasyPanel/Docker Compose, utilize a tag '$ImageTag'." -ForegroundColor Cyan
