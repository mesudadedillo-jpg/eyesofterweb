# Portal web EYESOFTER (ASP.NET Core 10) para Railway. Etapa 0 compila la app web; luego:
#  1. "build": el SDK de .NET compila y publica.
#  2. Imagen final con solo el runtime de ASP.NET, sin código fuente.

# ---------- Etapa 0: la app web (Kotlin/Wasm) desde EyesofterApp/ ----------
# Se publica en el portal bajo /app-web (wwwroot/app-web). Así la app también funciona en iPhone y
# computadoras desde el navegador, sin otro servicio en Railway.
#
# Esta etapa NUNCA debe tumbar el despliegue del portal. Gradle descarga herramientas de internet
# (Node, Yarn desde GitHub...) y a veces una descarga falla un momento (por ejemplo, GitHub
# respondió "618 jwt:expired" al bajar Yarn). Por eso:
#   1. Se intenta hasta 3 veces, esperando entre intentos.
#   2. Si aun así falla, el portal se publica igual SIN /app-web (la página "Descarga la app"
#      oculta el botón cuando no existe app-web/index.html). El aviso queda en el log del build.
FROM eclipse-temurin:21-jdk AS appweb
# Node 26, que Gradle descarga para Kotlin/Wasm, necesita libatomic y esta imagen no la trae.
RUN apt-get update && apt-get install -y --no-install-recommends libatomic1 && rm -rf /var/lib/apt/lists/*
WORKDIR /kmp
COPY EyesofterApp/ ./
RUN chmod +x gradlew \
 && mkdir -p /appweb \
 && for intento in 1 2 3; do \
      if ./gradlew --no-daemon --console=plain :app:webApp:wasmJsBrowserDistribution; then \
        cp -r app/webApp/build/dist/wasmJs/productionExecutable/. /appweb/; \
        echo "App web compilada en el intento $intento."; \
        break; \
      fi; \
      echo "AVISO: falló el intento $intento de compilar la app web."; \
      if [ "$intento" -lt 3 ]; then sleep 20; fi; \
    done \
 && if [ ! -f /appweb/index.html ]; then \
      echo "AVISO: no se pudo compilar la app web; el portal se publica sin /app-web."; \
    fi

# ---------- Etapa 1: compilar ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Primero solo el proyecto: si no cambian los paquetes, Docker reusa la restauración.
COPY EyesofterWeb/EyesofterWeb.csproj EyesofterWeb/
RUN dotnet restore EyesofterWeb/EyesofterWeb.csproj
COPY EyesofterWeb/ EyesofterWeb/
COPY --from=appweb /appweb/ EyesofterWeb/wwwroot/app-web/
RUN dotnet publish EyesofterWeb/EyesofterWeb.csproj -c Release -o /app --no-restore

# ---------- Etapa 2: ejecutar ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
# Fuentes y fontconfig: los PDF (QuestPDF) y los Excel (ClosedXML) las usan para medir el texto.
# libgssapi-krb5-2: la librería de PostgreSQL (Npgsql) la busca al arrancar; sin ella sale un aviso en el log.
RUN apt-get update \
 && apt-get install -y --no-install-recommends fontconfig fonts-dejavu-core libgssapi-krb5-2 \
 && rm -rf /var/lib/apt/lists/*
COPY --from=build /app .
ENV ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true
# La imagen de .NET trae el usuario sin privilegios "app": no se ejecuta como root.
USER app
# Railway define PORT; Program.cs lo lee.
EXPOSE 8080
ENTRYPOINT ["dotnet", "EyesofterWeb.dll"]
