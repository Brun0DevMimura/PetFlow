#!/usr/bin/env bash

# Script para Buildar e Enviar Imagens Docker do PetFlow para o Docker Hub
# Executar este script na raiz do projeto (onde fica a Solution PetFlow.sln)

set -e

echo "=========================================================="
echo "         PetFlow - Docker Build & Push Tool            "
echo "=========================================================="

# 1. Obter nome de usuário do Docker Hub
read -p "Digite seu nome de usuário do Docker Hub (ex: brunodevmimura): " docker_user
if [ -z "$docker_user" ]; then
    echo "Erro: O nome de usuário do Docker Hub é obrigatório."
    exit 1
fi

# 2. Obter a tag da imagem
default_tag="v12"
read -p "Digite a tag para a imagem (Pressione Enter para '$default_tag'): " image_tag
if [ -z "$image_tag" ]; then
    image_tag=$default_tag
fi

# 3. Perguntar se deseja fazer login no Docker Hub
read -p "Deseja realizar o login no Docker Hub agora? (S/N) (Enter para N): " do_login
if [ "$do_login" = "S" ] || [ "$do_login" = "s" ]; then
    echo "Efetuando docker login..."
    docker login
fi

# Definindo nomes das imagens
api_image="${docker_user}/petflow-api:${image_tag}"
web_image="${docker_user}/petflow-web:${image_tag}"
api_image_latest="${docker_user}/petflow-api:latest"
web_image_latest="${docker_user}/petflow-web:latest"

echo ""
echo "Preparando build das imagens:"
echo "  -> API: $api_image"
echo "  -> WEB: $web_image"

# 4. Build e Tag da API
echo ""
echo "[1/4] Buildando imagem PetFlow.Api..."
docker build -t "$api_image" -t "$api_image_latest" -f src/PetFlow.Api/Dockerfile .

# 5. Build e Tag do Web (Blazor)
echo ""
echo "[2/4] Buildando imagem PetFlow.Blazor..."
docker build -t "$web_image" -t "$web_image_latest" -f src/PetFlow.Blazor/Dockerfile .

# 6. Push das imagens para o Docker Hub
echo ""
echo "[3/4] Enviando imagem PetFlow.Api para o Docker Hub..."
docker push "$api_image"
docker push "$api_image_latest"

echo ""
echo "[4/4] Enviando imagem PetFlow.Blazor para o Docker Hub..."
docker push "$web_image"
docker push "$web_image_latest"

echo ""
echo "=========================================================="
echo " Sucesso! Imagens enviadas para o Docker Hub:"
echo "   - API: $api_image e $api_image_latest"
echo "   - WEB: $web_image e $web_image_latest"
echo "=========================================================="
echo "Agora você pode atualizar seu EasyPanel ou Docker Compose com estas imagens."
