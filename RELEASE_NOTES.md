<!-- lang:en -->
## What's new in 0.7.0

Flows are easier to build, reuse and share.

- **Export and import.** Export the open flow or all flows to a single `.flows.yaml` file (secret values blanked) and import it back, choosing Rename, Replace or Skip when a flow already exists. Sub-flows are carried along and requests are found again by path.
- **Easier variables.** Variable names are normalised (`token` and `{{token}}` mean the same), variables set by upstream scripts and blocks are suggested as you type, and an unresolved `{{name}}` explains which block should have set it.
- **Run details.** Select a step to see its request, status, headers and response, and read the final flow variables after a run. Send a step's request again on its own, and go back to any of the last five runs of a flow.
- **A more capable canvas.** Drop a link on empty space to create a connected node, copy, cut and paste nodes, rectangle selection, re-target a link, align and tidy, and open a sub-flow with a breadcrumb and Back.
- **Flow list and toolbar.** Search, rename and last-run status in the flow list, a guidance card for an empty flow, a resizable inspector panel and a compact, consistent toolbar.
- **Fix.** The Windows app no longer crashes at start-up because of a missing toolbar style.

### Known limits

- The macOS and Linux (Avalonia) views of Flows and the run animations have not been run on those systems. The views of the protocols, the mock conditions and the detached Monitors window are still Windows only.
- Monitors and mock servers only run while Yaapic is open.

<!-- lang:fr -->
## Nouveautés de la 0.7.0

Les flows sont plus faciles à construire, réutiliser et partager.

- **Export et import.** Exportez le flow ouvert ou tous les flows dans un seul fichier `.flows.yaml` (valeurs secrètes vidées) et réimportez-le en choisissant Renommer, Remplacer ou Ignorer quand un flow existe déjà. Les sous-flows suivent et les requêtes sont retrouvées par chemin.
- **Variables plus simples.** Les noms de variables sont normalisés (`token` et `{{token}}` sont équivalents), les variables définies par les scripts et blocs en amont sont suggérées à la saisie, et un `{{nom}}` non résolu explique quel bloc aurait dû le définir.
- **Détails d'exécution.** Sélectionnez une étape pour voir sa requête, son statut, ses en-têtes et sa réponse, et lisez les variables finales du flow après une exécution. Renvoyez la requête d'une étape seule et revenez à l'une des cinq dernières exécutions d'un flow.
- **Un canevas plus capable.** Relâchez un lien dans le vide pour créer un nœud connecté, copier, couper et coller des nœuds, sélection par rectangle, re-cibler un lien, aligner et ranger, ouvrir un sous-flow avec un fil d'Ariane et Retour.
- **Liste des flows et barre d'outils.** Recherche, renommage et dernier résultat dans la liste, carte d'aide pour un flow vide, panneau d'inspection redimensionnable et barre d'outils compacte et cohérente.
- **Correctif.** L'application Windows ne plante plus au démarrage à cause d'un style de barre d'outils manquant.

### Limites connues

- Les vues macOS et Linux (Avalonia) des flows et les animations d'exécution n'ont pas été lancées sur ces systèmes. Les vues des protocoles, les conditions de mock et la fenêtre Moniteurs détachée restent réservées à Windows.
- Les moniteurs et les serveurs de mock ne fonctionnent que tant que Yaapic est ouvert.
