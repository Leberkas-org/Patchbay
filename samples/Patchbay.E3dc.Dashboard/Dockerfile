FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Build.targets Directory.Packages.props global.json ./
COPY src/Patchbay/Patchbay.csproj src/Patchbay/
COPY src/Patchbay.E3dc/Patchbay.E3dc.csproj src/Patchbay.E3dc/
COPY samples/Patchbay.E3dc.Dashboard/Patchbay.E3dc.Dashboard.csproj samples/Patchbay.E3dc.Dashboard/
RUN dotnet restore samples/Patchbay.E3dc.Dashboard/Patchbay.E3dc.Dashboard.csproj

COPY src/Patchbay/ src/Patchbay/
COPY src/Patchbay.E3dc/ src/Patchbay.E3dc/
COPY samples/Patchbay.E3dc.Dashboard/ samples/Patchbay.E3dc.Dashboard/
RUN dotnet publish samples/Patchbay.E3dc.Dashboard/Patchbay.E3dc.Dashboard.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
ENTRYPOINT ["dotnet", "Patchbay.E3dc.Dashboard.dll"]
