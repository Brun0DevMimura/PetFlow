FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# Install Node.js for Tailwind CSS build
RUN apt-get -o Acquire::Check-Valid-Until=false update && apt-get install -y curl && \
    curl -fsSL https://deb.nodesource.com/setup_20.x | bash - && \
    apt-get install -y nodejs

# Copy project files first to leverage Docker cache
COPY ["src/PetFlow.Blazor/PetFlow.Blazor.csproj", "src/PetFlow.Blazor/"]
COPY ["src/PetFlow.Shared/PetFlow.Shared.csproj", "src/PetFlow.Shared/"]
COPY ["src/PetFlow.Domain/PetFlow.Domain.csproj", "src/PetFlow.Domain/"]

# Copy package.json to install dependencies
COPY src/PetFlow.Blazor/package*.json src/PetFlow.Blazor/
WORKDIR /src/src/PetFlow.Blazor
RUN npm install
WORKDIR /src

RUN dotnet restore "src/PetFlow.Blazor/PetFlow.Blazor.csproj"

COPY . .
WORKDIR "/src/src/PetFlow.Blazor"
RUN dotnet build "PetFlow.Blazor.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "PetFlow.Blazor.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM nginx:alpine AS final
WORKDIR /usr/share/nginx/html
COPY --from=publish /app/publish/wwwroot .
COPY src/PetFlow.Blazor/nginx.conf /etc/nginx/nginx.conf
COPY src/PetFlow.Blazor/entrypoint.sh /docker-entrypoint.sh
RUN chmod +x /docker-entrypoint.sh

EXPOSE 80
ENTRYPOINT ["/docker-entrypoint.sh"]
CMD ["nginx", "-g", "daemon off;"]
