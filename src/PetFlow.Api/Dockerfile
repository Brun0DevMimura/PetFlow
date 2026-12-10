FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
WORKDIR /app
EXPOSE 8080
EXPOSE 8081
ENV TZ=America/Sao_Paulo

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["src/PetFlow.Api/PetFlow.Api.csproj", "src/PetFlow.Api/"]
COPY ["src/PetFlow.Application/PetFlow.Application.csproj", "src/PetFlow.Application/"]
COPY ["src/PetFlow.Domain/PetFlow.Domain.csproj", "src/PetFlow.Domain/"]
COPY ["src/PetFlow.Infrastructure/PetFlow.Infrastructure.csproj", "src/PetFlow.Infrastructure/"]
COPY ["src/PetFlow.Shared/PetFlow.Shared.csproj", "src/PetFlow.Shared/"]
RUN dotnet restore "src/PetFlow.Api/PetFlow.Api.csproj"
COPY . .
WORKDIR "/src/src/PetFlow.Api"
RUN dotnet build "PetFlow.Api.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "PetFlow.Api.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "PetFlow.Api.dll"]
