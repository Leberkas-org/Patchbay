FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Build.targets Directory.Packages.props ./
COPY src/Patchbay.Eiscp.Generator/Patchbay.Eiscp.Generator.csproj src/Patchbay.Eiscp.Generator/
COPY src/Patchbay.Eiscp/Patchbay.Eiscp.csproj src/Patchbay.Eiscp/
COPY samples/Patchbay.Eiscp.WebRemote/Patchbay.Eiscp.WebRemote.csproj samples/Patchbay.Eiscp.WebRemote/
RUN dotnet restore samples/Patchbay.Eiscp.WebRemote/Patchbay.Eiscp.WebRemote.csproj

COPY src/ src/
COPY samples/Patchbay.Eiscp.WebRemote/ samples/Patchbay.Eiscp.WebRemote/
RUN dotnet publish samples/Patchbay.Eiscp.WebRemote/Patchbay.Eiscp.WebRemote.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://0.0.0.0:5289
EXPOSE 5289
ENTRYPOINT ["dotnet", "Patchbay.Eiscp.WebRemote.dll"]
