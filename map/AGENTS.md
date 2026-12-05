# Carte des concepts — tornado-dotnet-sdk

Une ligne par concept du SDK .NET de l'API publique TornadoAPI. Tous les SDK partagent ces concepts ; seuls les fichiers changent. Petit dépôt : la carte tient en deux fichiers, sans dossier de
fiches. Le code reste la référence ; chaque ligne cite `chemin:ligne`. L'entrée du
dépôt reste [README.md](../README.md).

## Selon la question

| Question | Aller à |
|---|---|
| Qu'est-ce que X ? | la ligne ci-dessous, puis la source citée |
| Ce nom désigne deux choses ? Quel chemin est encore actif ? | [CONTEXT.md](CONTEXT.md) |
| Que touche un changement de X ? | la source citée et ses appelants ; si la question revient, écrire une fiche (voir Règles) |

## Concepts

Relevés sur `main` le 2026-12-05. Univers : `live` actif, `leftover` résiduel, `ghost` non branché.

| Concept | Ce que c'est | Univers | Source |
|---|---|---|---|
| client | Point d'entrée : clé API, URL de base, délais | live | `src/TornadoApi/TornadoClient.cs:23` |
| client-options | Options de construction (URL, délai, nouvelles tentatives) | live | `src/TornadoApi/TornadoClientOptions.cs:12` |
| create-job | Création d'un job et ses options (format, résolution, découpe, live, destination) | live | `src/TornadoApi/TornadoClient.cs:142`, `src/TornadoApi/Models/CreateJob.cs:16`, `:130` |
| job | Job renvoyé par l'API, avec son statut et ses fichiers | live | `src/TornadoApi/Models/Job.cs:13`, `src/TornadoApi/TornadoClient.cs:155` |
| job-status | Statuts d'un job et statuts terminaux | live | `src/TornadoApi/Models/JobStatus.cs:6`, `:37` |
| wait | Attente d'un job ou d'un lot jusqu'à un statut terminal | live | `src/TornadoApi/WaitOptions.cs:8`, `src/TornadoApi/TornadoClient.cs:242`, `:326` |
| bulk | Création de plusieurs jobs en une requête | live | `src/TornadoApi/TornadoClient.cs:268`, `src/TornadoApi/Models/Bulk.cs:13` |
| batch | Lot : lecture, renommage, démarrage | live | `src/TornadoApi/TornadoClient.cs:281`, `:295`, `:311`, `src/TornadoApi/Models/Batch.cs:28` |
| metadata | Métadonnées d'une URL, Short YouTube, vidéo d'émission Spotify | live | `src/TornadoApi/TornadoClient.cs:349`, `:360`, `:371`, `src/TornadoApi/Models/Metadata.cs:11` |
| usage | Consommation du compte | live | `src/TornadoApi/TornadoClient.cs:382`, `src/TornadoApi/Models/Usage.cs:11` |
| storage | Destination de stockage portée par le job ou par le compte | live | `src/TornadoApi/Models/Storage.cs:8`, `:33` |
| errors | Hiérarchie des erreurs par statut HTTP | live | `src/TornadoApi/Exceptions.cs:7`, `:24`, `src/TornadoApi/Internal/ErrorFactory.cs` |
| retry | Nouvelles tentatives sur 429 et 5xx | live | `src/TornadoApi/TornadoClientOptions.cs:42` |
| webhook | Vérification et lecture des webhooks | live | `src/TornadoApi/Webhooks/TornadoWebhooks.cs:42`, `:60`, `:115`, `src/TornadoApi/Webhooks/WebhookEvents.cs:36` |

## Règles

- Quand un concept demande plus qu'une ligne, créer `objects/<slug>.md` à partir du
  modèle de TornadoAPI (`internal-docs/map/_templates/object.md`) et lier la ligne.
- Ce fichier est la source ; `AGENTS.md` en est la copie générée par
  `python3 ../TornadoAPI/scripts/sync_map_entry.py --map-dir map`
  (depuis la racine du dépôt). Ne jamais éditer `AGENTS.md` à la main.
