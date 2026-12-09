FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY src/Web/ src/Web/
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages, sharing=locked \
    dotnet publish src/Web/TourneyHub.Web/TourneyHub.Web.csproj -c Release -o /app/publish

FROM nginx:1.27-alpine AS final
COPY deploy/nginx/web.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/publish/wwwroot /usr/share/nginx/html
EXPOSE 80