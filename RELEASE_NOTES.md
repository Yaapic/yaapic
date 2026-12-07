<!-- lang:en -->
## What's new in 0.6.0

Yaapic now chains requests into flows.

- **Flows.** Build a test scenario on a canvas: send saved requests, check responses, branch on conditions, loop over a list, wait, set variables and assert. Flows are saved as files in the `flows` folder of your workspace, so they go into Git. Run one and read the results step by step, then export a JSON or JUnit report.
- **Sub-flows.** A flow can call another flow, with its own inputs and outputs, so a chain such as "log in" is built once and reused. Calls are checked for cycles and missing flows.
- **Run visuals.** While a flow runs, nodes and links show their state (running, passed, failed, skipped, not reached) with colours and badges, and a screen reader reads the same status. Animations follow your system's reduced-motion setting.
- **A comfortable canvas.** Collapsible results panel, step selection that reveals the node, drag, zoom, fit to view, undo and redo, and a full keyboard mode.
- **Flows from the command line.** `yaapic-cli flow <workspace> --flow <name>` runs a flow in a terminal or a CI job and writes a JUnit or JSON report.

### Known limits

- The macOS and Linux (Avalonia) views of Flows and the run animations have not been run on those systems. The views of the protocols, the mock conditions and the detached Monitors window are still Windows only.
- Monitors and mock servers only run while Yaapic is open.

<!-- lang:fr -->
## Nouveautés de la 0.6.0

Yaapic enchaîne maintenant les requêtes en flows.

- **Flows.** Construisez un scénario de test sur un canevas : envoyez des requêtes enregistrées, vérifiez les réponses, branchez selon des conditions, bouclez sur une liste, attendez, définissez des variables et faites des assertions. Les flows sont enregistrés comme fichiers dans le dossier `flows` de votre espace de travail et peuvent donc aller dans Git. Lancez-en un, lisez les résultats étape par étape, puis exportez un rapport JSON ou JUnit.
- **Sous-flows.** Un flow peut en appeler un autre, avec ses propres entrées et sorties : une chaîne comme « se connecter » se construit une fois et se réutilise. Les appels sont vérifiés (cycles, flows manquants).
- **Visuels d'exécution.** Pendant l'exécution, les nœuds et les liens montrent leur état (en cours, réussi, échoué, ignoré, non atteint) par des couleurs et des pastilles, et un lecteur d'écran lit le même état. Les animations suivent le réglage de réduction des animations du système.
- **Un canevas confortable.** Panneau de résultats repliable, sélection d'une étape qui révèle le nœud, glisser, zoom, ajuster à la vue, annuler et rétablir, et un mode clavier complet.
- **Les flows en ligne de commande.** `yaapic-cli flow <espace> --flow <nom>` exécute un flow dans un terminal ou un job CI et écrit un rapport JUnit ou JSON.

### Limites connues

- Les vues macOS et Linux (Avalonia) des flows et les animations d'exécution n'ont pas été lancées sur ces systèmes. Les vues des protocoles, les conditions de mock et la fenêtre Moniteurs détachée restent réservées à Windows.
- Les moniteurs et les serveurs de mock ne fonctionnent que tant que Yaapic est ouvert.
