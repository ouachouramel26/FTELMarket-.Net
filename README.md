# FTELMarket - Backend .NET

Projet réalisé pour le TP1 de .NET (Master 2 GIL, Université de Rouen Normandie).

L'objectif de ce TP est de remplacer le stockage temporaire en mémoire de l'API par une base de données PostgreSQL tournant sous Docker, avec Entity Framework Core.

## Outils nécessaires

- .NET SDK 10
- Docker Desktop
- Outil dotnet-ef : dotnet tool install --global dotnet-ef

## Lancer le projet en local

1. Démarrer le conteneur PostgreSQL avec Docker :
docker run -d --name ftelmarket-db -e POSTGRES_USER=postgres -e POSTGRES_PASSWORD=postgres -e POSTGRES_DB=ftelmarket -p 5432:5432 postgres:17
(Si le conteneur existe déjà sur la machine, il suffit de lancer : docker start ftelmarket-db)

2. Appliquer les migrations pour créer les tables et les catégories :
cd FTELMarket
dotnet ef database update

3. Démarrer le serveur backend :
dotnet run

L'API tourne ensuite sur http://localhost:5082 et accepte les requêtes du front-end depuis http://localhost:3000.

## Structure du projet

- Controllers/CatalogController.cs : gestion des routes CRUD pour les produits et récupération des catégories
- Infrastructure/Entities/ : classes Product et Category
- Infrastructure/Configurations/ : configuration Fluent API des tables, contraintes et données initiales
- Infrastructure/FtelMarketDbContext.cs : contexte Entity Framework connecté à PostgreSQL
- Migrations/ : historique des migrations de la base de données

## Routes de l'API

- GET /api/categories : liste les catégories de jeux
- GET /api/products : liste tous les produits enregistrés
- POST /api/products : ajoute un nouveau produit
- PUT /api/products/{id} : modifie un produit existant
- DELETE /api/products/{id} : supprime un produit
