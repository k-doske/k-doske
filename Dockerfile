FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/KDoske/KDoske.csproj src/KDoske/
RUN dotnet restore src/KDoske/KDoske.csproj
COPY src/KDoske/ src/KDoske/
RUN dotnet publish src/KDoske/KDoske.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV PORT=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "KDoske.dll"]
