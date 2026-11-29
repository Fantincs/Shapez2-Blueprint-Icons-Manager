# ARCHITECTURE.md

Statut : P0, P1, P2 et P3 (sélection multiple) implémentés (`Icons/`, `History/`, `Persistence/`, `UI/`). Adapter à la taille réelle du mod (petit). Pas d'interfaces « au cas où ».

## Arborescence

```
src/BlueprintManager/
├── BlueprintManager.csproj       netstandard2.1, LangVersion 9 (comme les samples officiels)
├── manifest.json             dépendance Shapez Shifter ^1.2.0 uniquement
├── translations.json         13 langues du jeu — clés "blueprint-manager.*"
├── BlueprintManagerMod.cs       IMod : crée les hooks, les suit, Dispose() les libère
├── Icons/
│   ├── IconSetClipboard.cs   ensemble copié (BlueprintIcon immuable → simple référence)
│   ├── IconSetStore.cs       lecture/écriture de clipboard.json
│   └── IconCategories.cs     (P2) classement des ids d'icônes en onglets — logique pure, testable
├── History/                  (P1)
│   ├── RecentIconHistory.cs  liste MRU sans doublon, taille max — logique pure, testable
│   └── RecentIconStore.cs    lecture/écriture JSON (persistance)
├── UI/
│   ├── IconConfiguratorButtons.cs   hooks Init* du dialogue d'édition → crée les boutons (clone HUDIconButton)
│   ├── IconButtonsView.cs           clics Copier/Coller, état grisé
│   ├── NameFieldShifter.cs          décale le champ Nom tant que le configurateur est visible
│   ├── RecentIconsSection.cs        (P1) hook HUDDialog.Show → section « Dernières utilisées » + enregistrement des choix
│   ├── IconCategoryTabs.cs          (P2) hook HUDDialog.Show → rangée d'onglets à la place du titre « Icônes »
│   ├── IconTabsView.cs              (P2) sélection d'onglet : affiche/masque les tuiles natives
│   └── NativeIconButton.cs          recherche et clonage du bouton icône natif (P0 + P2)
├── Library/                  (P3) sélection multiple de la bibliothèque
│   ├── LibrarySelection.cs   état du mode + éléments cochés — logique pure, testable
│   ├── LibraryMultiSelect.cs hooks (Run, Ctrl+clic de ligne, rafraîchissement des colonnes), déplacement groupé
│   └── RowCheckbox.cs        case + teinte ajoutées à une ligne de la bibliothèque
├── Persistence/JsonFile.cs   lecture tolérante / écriture atomique des JSON du mod
└── (Compat/ seulement si un besoin spécifique à Folder Icons apparaît — aujourd'hui aucun)
tests/BlueprintManager.Tests/      console net9.0 sans dépendance, lie les fichiers de logique pure (`dotnet run --project tests/BlueprintManager.Tests`)
```

## Principes
- **Une seule intégration UI** : `HUDBlueprintIconConfigurator`. Elle couvre blueprints et dossiers Folder Icons sans les connaître.
- Logique pure (MRU, (dé)sérialisation de `string[]`) séparée des hooks Unity → testable hors jeu.
- Données manipulées sous forme `SerializedBlueprintIcon.Data` (`string[]`) aux frontières de persistance ; `BlueprintIcon` dans l'UI.
- Hooks via `ShapezShifter.SharpDetour.DetourHelper` (postfix sur `Construct`/`OnDispose`), suivis dans une liste et libérés dans `Dispose()`.
- Éléments UI : cloner un bouton natif existant du dialogue (apparence, survol, désactivation) plutôt que construire des boutons à la main.
- Pas de travail par frame : l'état « Coller activé » se met à jour à la copie et à l'ouverture du dialogue.

## Build & déploiement local
- Variables : `SPZ2_PATH`, `SPZ2_PERSISTENT` (posées par `--set-modding-env-vars`), `SPZ2_SHIFTER` = chemin complet de
  `ShapezShifter.dll` (Workshop : `...\workshop\content\2162800\3542611357\ShapezShifter.dll`), à définir manuellement.
- `dotnet build` → sortie dans `$(SPZ2_PERSISTENT)\mods\BlueprintManager` (convention des samples officiels) = installation locale.
- ⚠️ Si le mod Workshop (id 3847120618) est installé, `dotnet build` crée un **doublon** dans `<persistent>/mods` : se désabonner pendant le développement, ou retirer la copie locale avant de jouer.
- Débogage : `Player.log` ; logs préfixés automatiquement par le jeu.
- Logo Workshop seul : `publishing/update-preview.ps1 -SteamUser <login>` (envoie uniquement `preview.png`, ne touche ni titre, ni description, ni fichiers).
- Publication Workshop : `publishing/publish.ps1 -SteamUser <login>` (build Release dans `publishing/build/`, hors du dossier mods du jeu, copie des seuls fichiers utiles dans `publishing/content/`, génère le .vdf depuis `workshop-item.json` + `workshop-description.txt`, lance steamcmd ; l'utilisateur tape lui-même mot de passe et Steam Guard). `-DryRun` pour préparer sans envoyer. **Mise à jour** (id connu) : seuls les fichiers et la note de version sont envoyés, la page Steam (titre, description, image, visibilité) n’est pas touchée ; `-UpdatePage` pour écraser aussi titre, description et image (la visibilité seulement avec `-SetVisibility`) ; `-UpdateDescription` pour n’envoyer en plus que la description. Les images supplémentaires (GIF, captures) ne passent pas par steamcmd : à ajouter sur la page. Visibilité initiale 2 = privé. Les captures supplémentaires (`publishing/screenshot-*.jpg`) s'ajoutent à la main sur la page Workshop.
- Données du mod : `<persistent>/BlueprintManager/` (`clipboard.json`, `recent-icons.json`), via `Application.persistentDataPath` ; écriture atomique (fichier temporaire puis remplacement), JSON invalide → ignoré avec un warning.
- SDK installé : .NET SDK 9.0.306 (suffisant pour netstandard2.1).
