FROM mcr.microsoft.com/dotnet/sdk:10.0 AS construction
WORKDIR /source
COPY ReunionMensuelle.Core/ ReunionMensuelle.Core/
COPY ReunionMensuelle.Serveur/ ReunionMensuelle.Serveur/
RUN dotnet publish ReunionMensuelle.Serveur -c Release -o /publication

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /application
COPY --from=construction /publication .
RUN mkdir /donnees && chown app:app /donnees
ENV BaseDeDonnees=/donnees/reunion.db
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "ReunionMensuelle.Serveur.dll"]
