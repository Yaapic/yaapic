<!-- lang:en -->
## What's new in 0.8.0

Yaapic can be extended with plugins, and it gets an optional AI assistant.

- **Plugins.** Add code generators, importers and exporters, authentication methods and script snippets written in JavaScript or Lua. Install a plugin for you or for a workspace, review what it asks to do (including the hosts it may call) before approving it, then enable, disable or remove it from the new Plugins section. Plugins run in the same sandbox as scripts, with time and memory limits.
- **Plugin tools.** `yaapic-cli run` signs requests with plugin authentication (`--no-plugins` and `--trust-workspace-plugins` control which plugins are used), and `yaapic-cli plugin validate` and `plugin pack` check and package a plugin. Two sample plugins are in `samples/plugins/`.
- **AI assistant (off by default).** Turn it on in the AI settings after reading and accepting what is sent. It explains a response, generates tests, writes a description for a folder and creates a request from a description (a pasted cURL command is converted locally, with no call). It works with Anthropic and with OpenAI-compatible servers, including local ones such as Ollama. You see and can trim exactly what will be sent before each message, secrets are masked, and the API key is kept in the vault. Proposals are shown as a diff and nothing is applied without your click.
- **Fix.** The wiki publication script now does a dry run by default.

### Known limits

- The plugin and AI screens exist on Windows only. The macOS and Linux (Avalonia) views, and the documentation pages for both features, are not written yet.
- Some interactive checks of the AI screens have not been done: Ctrl+Enter to send, cancelling the consent prompt, tab order and accessible names, and resizing the assistant panel.
- Monitors and mock servers only run while Yaapic is open.

<!-- lang:fr -->
## Nouveautés de la 0.8.0

Yaapic peut être étendu par des plugins, et reçoit un assistant IA optionnel.

- **Plugins.** Ajoutez des générateurs de code, des importeurs et exporteurs, des méthodes d'authentification et des snippets de script écrits en JavaScript ou en Lua. Installez un plugin pour vous ou pour un espace de travail, vérifiez ce qu'il demande (dont les hôtes qu'il peut appeler) avant de l'approuver, puis activez-le, désactivez-le ou supprimez-le depuis la nouvelle section Plugins. Les plugins tournent dans le même bac à sable que les scripts, avec des limites de temps et de mémoire.
- **Outils pour les plugins.** `yaapic-cli run` signe les requêtes avec l'authentification des plugins (`--no-plugins` et `--trust-workspace-plugins` choisissent les plugins utilisés), et `yaapic-cli plugin validate` et `plugin pack` vérifient et empaquettent un plugin. Deux plugins d'exemple sont dans `samples/plugins/`.
- **Assistant IA (désactivé par défaut).** Activez-le dans les réglages IA après avoir lu et accepté ce qui est envoyé. Il explique une réponse, génère des tests, rédige la description d'un dossier et crée une requête à partir d'une description (une commande cURL collée est convertie localement, sans appel). Il fonctionne avec Anthropic et avec les serveurs compatibles OpenAI, dont les serveurs locaux comme Ollama. Vous voyez et pouvez réduire exactement ce qui sera envoyé avant chaque message, les secrets sont masqués et la clé d'API reste dans le coffre. Les propositions s'affichent sous forme de différences et rien n'est appliqué sans votre clic.
- **Correctif.** Le script de publication du wiki fait désormais une simulation par défaut.

### Limites connues

- Les écrans des plugins et de l'IA n'existent que sous Windows. Les vues macOS et Linux (Avalonia) et les pages de documentation des deux fonctions ne sont pas encore écrites.
- Certaines vérifications interactives des écrans IA n'ont pas été faites : Ctrl+Entrée pour envoyer, annulation du consentement, ordre de tabulation et noms accessibles, redimensionnement du panneau de l'assistant.
- Les moniteurs et les serveurs de mock ne fonctionnent que tant que Yaapic est ouvert.
