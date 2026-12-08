FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY Directory.Packages.props .editorconfig ./
COPY WebForum/Directory.Build.props WebForum/
COPY WebForum/Analyzers/WebForum.Analyzers.csproj WebForum/Analyzers/
COPY WebForum/Domain/Domain.csproj WebForum/Domain/
COPY WebForum/Application/Application.csproj WebForum/Application/
COPY WebForum/Infrastructure/Infrastructure.csproj WebForum/Infrastructure/
COPY WebForum/WebForum/WebForumApi.csproj WebForum/WebForum/
RUN dotnet restore WebForum/WebForum/WebForumApi.csproj
COPY WebForum/ WebForum/
RUN dotnet publish WebForum/WebForum/WebForumApi.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
RUN mkdir /app/keys && chown app:app /app/keys
ENV ASPNETCORE_HTTP_PORTS=8080
ENV DataProtection__KeyPath=/app/keys
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "WebForumApi.dll"]
