<!-- lang:en -->
## What's new in 0.5.0

Yaapic now speaks more than HTTP.

- **New protocols.** Create WebSocket, Server-Sent Events, Socket.IO, MQTT, gRPC, GraphQL and SOAP requests. Streaming protocols show their messages in a log view; gRPC loads services from server reflection or from `.proto` files in the workspace and can generate example messages; GraphQL has a schema explorer; SOAP faults are shown clearly. Protocol requests appear in the request editor, the tree and the tabs like any other.
- **Mock route conditions.** A mock route can be selected by header (and other conditions), and an unmatched request explains which condition was not met. Unsaved edits to mock servers and routes are tracked, and Save stays visible.
- **Detachable Monitors.** The Monitors view can be detached into its own window and docked back.

### Known limits

- The macOS and Linux (Avalonia) views of the new protocols, the new mock conditions and the detached Monitors window are not done yet; they have not been run on those systems.
- Monitors and mock servers only run while Yaapic is open.

<!-- lang:fr -->
## Nouveautés de la 0.5.0

Yaapic parle maintenant plus que le HTTP.

- **Nouveaux protocoles.** Créez des requêtes WebSocket, Server-Sent Events, Socket.IO, MQTT, gRPC, GraphQL et SOAP. Les protocoles de flux affichent leurs messages dans un journal ; gRPC charge les services par réflexion du serveur ou depuis des fichiers `.proto` de l'espace de travail et sait générer des messages d'exemple ; GraphQL a un explorateur de schéma ; les fautes SOAP sont bien affichées. Les requêtes de protocole apparaissent dans l'éditeur, l'arbre et les onglets comme les autres.
- **Conditions de routes de mock.** Une route de mock peut être choisie selon un en-tête (et d'autres conditions), et une requête sans correspondance explique la condition non remplie. Les modifications non enregistrées des serveurs et routes de mock sont suivies, et Enregistrer reste visible.
- **Moniteurs détachables.** La vue Moniteurs peut être détachée dans sa propre fenêtre puis rattachée.

### Limites connues

- Les vues macOS et Linux (Avalonia) des nouveaux protocoles, des conditions de mock et de la fenêtre Moniteurs détachée ne sont pas faites ; elles n'ont pas été lancées sur ces systèmes.
- Les moniteurs et les serveurs de mock ne fonctionnent que tant que Yaapic est ouvert.
