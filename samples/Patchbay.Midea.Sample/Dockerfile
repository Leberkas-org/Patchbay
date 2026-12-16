FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Build.targets Directory.Packages.props ./
COPY src/Patchbay.Midea/Patchbay.Midea.csproj src/Patchbay.Midea/
COPY samples/Patchbay.Midea.Sample/Patchbay.Midea.Sample.csproj samples/Patchbay.Midea.Sample/
RUN dotnet restore samples/Patchbay.Midea.Sample/Patchbay.Midea.Sample.csproj

COPY src/Patchbay.Midea/ src/Patchbay.Midea/
COPY samples/Patchbay.Midea.Sample/ samples/Patchbay.Midea.Sample/
RUN dotnet publish samples/Patchbay.Midea.Sample/Patchbay.Midea.Sample.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
ENTRYPOINT ["dotnet", "Patchbay.Midea.Sample.dll"]
