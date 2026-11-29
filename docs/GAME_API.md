# GAME_API.md — connaissances vérifiées sur le jeu

**Version de référence : Shapez 2 `1.2.0-rc3`** (fichier `version`), Steam buildid `24668948`, Unity `6000.3.19f1`, Mono.
Installation : `D:\SteamLibrary\steamapps\common\shapez 2` (utiliser `SPZ2_PATH`, pas ce chemin).
Légende : ✅ lu dans le code décompilé · 🧪 observé dans les fichiers/logs · ❓ hypothèse à vérifier en jeu.

## 1. Représentation d'un ensemble d'icônes

| Type | Assembly | Rôle |
|---|---|---|
| `BlueprintIcon` (namespace global) | SPZGameAssembly | ✅ **Immuable**. `IReadOnlyList<IBlueprintIconComponent> Components` (4 slots en pratique). `Equals` = `SequenceEqual`. `Serialize()` → `SerializedBlueprintIcon`. `static FromSerialized(SerializedBlueprintIcon)`. `DefaultBuildingBlueprintIcon`, `DefaultIslandBlueprintIcon`. |
| `IBlueprintIconComponent` | SPZGameAssembly | ✅ interface ; `Serialize()` → string. |
| `BlueprintIconComponentIcon(GameIconId)` | SPZGameAssembly | ✅ sérialisé `"icon:<Id>"`. |
| `BlueprintIconComponentShape(string shapeHash)` | SPZGameAssembly | ✅ sérialisé `"shape:<code>"` (ex. `shape:RbRbRuRu:RuRuRbRb`). |
| `SerializedBlueprintIcon` | SPZGameAssembly | ✅ `string[] Data`. |
| `Game.Core.Research.GameIconId` | SPZGameAssembly | ✅ struct `{ string Id }`, égalité par `Id`. |

**Emplacements vides** — deux représentations coexistent (✅ `HUDBlueprintIconRenderer.RebuildView`, 🧪 fichiers) :
- `null` dans `Components` / `Data` ;
- `BlueprintIconComponentIcon("Empty")` → `"icon:Empty"` (c'est l'entrée « vide » insérée en tête du sélecteur).
Les deux sont rendus pareil (sprite de slot vide). **Le copier-coller doit conserver la valeur exacte** (ne pas normaliser).

**Repli (collapse)** ✅ : si un seul slot non vide et `AllowCollapse`, le rendu affiche une seule grande icône.
Le configurateur d'édition force `AllowCollapse = false`.

**Mélange formes/icônes** ✅ autorisé librement (chaque slot est indépendant).

## 2. Stockage sur disque 🧪

- Blueprints : `<persistent>/blueprints/**.spz2bp` = `SHAPEZ2-5-<base64 gzip JSON>` suivi d'une annotation
  `[{"Type":"BlueprintIcon, SPZGameAssembly, ...","Content":"{\"Data\":[...4 strings|null...]}"}]_<n>$`.
- Barre d'outils : `<persistent>/blueprints/toolbar.json` (`{"Entries":[chemins relatifs|null ×9]}`).
- Dossiers (Folder Icons, pas natif) : `<dossier>/.spz2meta` = `SHAPEZ2-FOLDER-1-<base64 gzip JSON>$`,
  JSON `{"Icon":{"Data":[...]},"Favorited":bool,"Archived":bool}` — **même format `SerializedBlueprintIcon`**.
- `<persistent>` = `%USERPROFILE%\AppData\LocalLow\tobspr Games\shapez 2` (= `SPZ2_PERSISTENT`).

## 3. UI d'édition des icônes (assembly `Game.Hud`)

### `HUDEditBlueprintLibraryEntryDialog : HUDDialog` ✅
Dialogue « Modifier le blueprint / dossier ».
- `InitForNew(string, BlueprintLibraryFolder, BlueprintIcon)`, `InitForNewFolder(string, BlueprintLibraryFolder)`, `InitForExisting(IBlueprintLibraryEntry)`.
- Champ privé `HUDBlueprintIconConfigurator UIIconConfigurator`, `GameObject UIFolderIcon`.
- Natif : pour un dossier (`icon == null`) le configurateur est **masqué** et `UIFolderIcon` affiché.
- `HandleConfirm()` → `_OnEdited.Invoke(new EditResult(name, UIIconConfigurator.Icon, parent, override, version))`.
- Utilise déjà `GUIUtility.systemCopyBuffer` pour « Remplacer depuis le presse-papiers » (contenu du blueprint, pas les icônes).

### `HUDBlueprintIconConfigurator : HUDComponent` ✅ — **point d'intégration principal du P0**
- `[SerializeField] Button[] UIButtons` (un bouton par slot), `HUDBlueprintIconRenderer UIIconRenderer`,
  `PrefabReference<HUDChooseBlueprintIconComponentDialog> UIIconChooserDialog`.
- `public BlueprintIcon Icon { get; set; }` → délègue au renderer (le setter rafraîchit la vue).
- `[Construct] Construct(IUISoundPlayer, IHUDDialogStack)` : branche les boutons.
- `ConfigureIcon(int index)` : ouvre le sélecteur, `OnSelected` → remplace `Components[index]` et réassigne `Icon`.
- Utilisé uniquement dans `HUDEditBlueprintLibraryEntryDialog` (grep sur les assemblies décompilées).

### `HUDBlueprintIconRenderer : HUDComponent` ✅
`Icon` (setter non-null, sinon `ArgumentNullException`), `AllowCollapse`, `RebuildView()`. Icône inconnue → warning
« Blueprint icon not found (could be outdated) » + sprite vide (pas de crash).

### `HUDChooseBlueprintIconComponentDialog : HUDDialog` ✅ — **point d'intégration du P1**
- `IEvent<IBlueprintIconComponent> OnSelected` (`MultiRegisterEvent`, vidé à `OnClear`).
- Conteneurs : `RectTransform UIShapeContainer`, `RectTransform UIIconContainer` ; bouton `UICustomShapeButton` (saisie d'un code de forme).
- Préfabs : `PrefabViewReference<HUDChooseBlueprintIconSprite> UIIconPrefab`, `PrefabViewReference<HUDChooseBlueprintIconShape> UIShapePrefab`.
- `Construct(IGameData, IHUDDialogStack)` → `BuildShapesList()` (28 codes en dur) puis `BuildSpritesList()`
  (tous `GameData.IconIds`, triés ordinalement, `"Empty"` inséré en tête, dédoublonnés par sprite).
- Clic → `Close()` puis `_OnSelected.Invoke(component)`.
- `TryAddShape(string)` privé : crée une vignette de forme (réutilisable pour l'historique).
- 🧪 **Il n'y a pas d'onglets** : « Formes » et « Icônes » sont deux **sections** d'une même liste verticale (dump P0.2). Voir § 7.

## 4. Catalogue d'icônes ✅
- `IGameData.IconIds : IReadOnlyCollection<GameIconId>`, `IGameData.GetIcon(GameIconId) : Sprite` (exception si absent).
- `GameIconCollection.Load(...)` : 3 sources → identifiants :
  - sprites nommés (ex. `RailPathGroup`, `Number4`, `ArrowDown`, `Platforms`, `Buildings`, `TrainStopsGroup`) ;
  - `building.<MetaBuildingDefinitionGroup.Id>` ;
  - `layout.<MetaIslandDefinition.Id>` (ex. `layout.Layout_TrainLoader_Shapes`, `layout.Foundation_1x3`).
- Aucune catégorie explicite sur les icônes. Pistes P2 : préfixes `building.`/`layout.`, catégories des groupes de bâtiments, suffixes `Group`.
- Mesuré en jeu (1.2.0-rc3, 2026-11-29, export P2) : **225 identifiants**, dont 63 `building.*` et 53 `layout.*`.
- Le sélecteur (`HUDChooseBlueprintIconComponentDialog.BuildSpritesList`) trie les ids en ordinal, insère `Empty` en tête
  et **ignore les ids dont le sprite a déjà été affiché** (HashSet de `Sprite`) : **191 tuiles visibles** (ex. 5 splitters = 1 tuile).
- `RootToolbarElementData` **n'est pas résoluble** via le resolver du sélecteur (`TryResolve` → false) : l'arbre de la barre
  d'outils n'est pas accessible depuis ce dialogue. Le classement P2 se fait donc par règles sur les ids (cf. `src/BlueprintManager/Icons/IconCategories.cs`).

- `HUDIconButton.Active` (setter) : affiche le fond `ActiveBg` et passe l'icône à alpha 1 (0,75 sinon) — utilisé pour l'onglet actif (1.2.0-rc3).
- `HUDLocalizedText` expose `Color`, `FontSize`, `Alignment` (TMP) ; le `TMP_Text` est sur le même GameObject (1.2.0-rc3).
- `HUDChooseBlueprintIconSprite.IconId` a un getter public (1.2.0-rc3).

## 5. Bibliothèque de blueprints
- `HUDBlueprintLibrary` (Game.Hud) ✅ : sur `OnEdited` d'un blueprint existant, si `!data.Icon.Equals(entry.BlueprintIcon)` →
  `entry.BlueprintIcon = data.Icon` puis `BlueprintLibrary.TrySaveChangedBlueprint(entry)`. **Sauvegarde native à la validation du dialogue.**
- `BlueprintLibraryEntry` (SPZGameAssembly) ✅ : `BlueprintIcon BlueprintIcon { get; set; }` (non-null).
- `BlueprintLibraryFolder`, `IBlueprintLibraryEntry`, `BlueprintLibraryEntryBase._MetadataChanged` (utilisé par Folder Icons pour rafraîchir).
- `BlueprintLibrary.RefreshToolbarIfEntryIsContained(IBlueprintLibraryEntry[])`.

### Bibliothèque : interaction (1.2.0-rc3, lu dans le code, 2026-11-29) ✅
- `HUDBlueprintLibrary` (Game.Hud, `HUDPart`) : `public void Run()` appelé au démarrage (rafraîchit la bibliothèque) ;
  champs privés `UIButtonRefresh`, `UIButtonOpenLibraryFolder` (barre d'outils), `UIFolderNavigators` (colonnes).
  `Show()`/`Hide()` privés ; `Hide` désactive l'objet après l'animation. Échap (`global.cancel`) ferme la bibliothèque.
- Clic gauche sur une ligne : `HUDBlueprintLibraryNavEntry.OnButtonClicked` (privé) → `OnClicked` → navigateur
  `SelectEntry` → `OnEntrySelected` → plan : `BlueprintStarter.StartBlueprintPlacement` ; dossier : ouvre la colonne suivante.
  Clic droit : `OnEditRequested` (fenêtre Éditer). Pas de sélection multiple native.
- Glisser-déposer : `HUDDragHandler` lit `HUDDragSource` sur l'élément **survolé lui-même** (pas de recherche dans les
  parents) ; dépôt sur ligne dossier (`IHUDDragTarget` de la ligne) ou colonne → `OnMoveRequested(entry, dossier)` public
  sur chaque `HUDBlueprintLibraryFolderNavigator` → `HUDBlueprintLibrary.RequestMove` → `IBlueprintLibrary.TryMoveEntry`.
- `IBlueprintLibrary.TryMoveEntry(entry, dossier)` : plan = `TrySaveEntry` au nouvel endroit (sans écraser) puis
  `TryRemoveEntry` de l'ancien (le plan devient une **nouvelle** entrée) ; dossier = `Directory.Move` (échoue si le nom
  existe). `OnFullyRefreshed` : toutes les entrées sont reconstruites.
  Coût d'un déplacement de plan : `BlueprintExporter.Export` (sérialisation complète) + écriture + `File.Delete` +
  tri et rafraîchissement des colonnes — plusieurs plans dans la même image figent l'écran (constaté en jeu).
- Texte d'une ligne : champ privé `HUDBlueprintLibraryNavEntry.UIText` (`HUDLocalizedText`, TMP sur le même objet) ;
  il occupe toute la largeur de la ligne (un ajout à droite le chevauche sur les noms longs).
- Tri d'un dossier : `BlueprintLibraryFolder` trie `_Children` (`Sort`) avec `CompareTo` des entrées : dossiers avant
  plans, puis `string.Compare(Title, …, InvariantCultureIgnoreCase)` (alphabétique sans casse). Lignes affichées dans cet ordre.
- Folder Icons ajoute un bouton dans la barre d'outils de la bibliothèque (vu en jeu : un bouton ajouté en dernier la chevauche).
- `HUDBlueprintLibraryFolderNavigator.RefreshChildList` (privé) crée/réordonne les lignes ; lignes réutilisées par le jeu.
- Texte localisé avec variable : `"<count/> …"` dans la traduction (balise **auto-fermante** : `<count>` seul fait planter le jeu au chargement des mods, « unclosed xml tags ») + `"clé".T().Bind("count", new RawText("3"))`.

## 6. Modding ✅
- `IMod : IDisposable` (Game.Core.Modding), constructeur `(Core.Logging.ILogger logger)`.
- Mods locaux : `GameEnvironmentManager.ModsPath` = `<persistent>/mods`. 🧪 Un mod local est chargé après les mods Workshop ;
  préfixe de log = nom du dossier + version (`BlueprintManager[0.1.0] ...`), contre l'ID Workshop pour les mods Steam (`3757148462[1.0.1]`).
- 🧪 **`IMod.Dispose()` n'est pas appelé à la fermeture du jeu** (aucun log de Dispose, 2026-11-28). Ne jamais différer une sauvegarde
  à `Dispose()` : écrire `clipboard.json` / `recent-icons.json` immédiatement à chaque changement.
- 🧪 `ERROR: Shader ... DBufferClear ... not supported on this GPU` apparaît aussi sans notre mod : bruit du moteur, à ignorer.
- `--set-modding-env-vars` (`ModLoadingStep.SetupPathEnvironmentVariable`) : pose `SPZ2_PATH` et `SPZ2_PERSISTENT`
  (portée **User**). **Ne pose pas `SPZ2_SHIFTER`.** État actuel sur la machine : aucune des trois n'est définie.
- Cycle de session (hookable, utilisé par Folder Icons) : `GameSessionOrchestrator.Prepare(...)`,
  `Init_4_1_EssentialDependencies(...)`, `Init_8_HUD()` ; `orchestrator.HUD.DependencyContainer` pour injecter des composants HUD.
- Injection HUD : `IDependencyResolver.Inject(component)` sur un composant instancié (ex. `HUDLocalizedText`, `HUDToggleControl`).
- Localisation : `TranslationId`, `"clé".T()`, `HUDLocalizedText._Translation.Id`, fichier `translations.json` par mod.

## 7. Hiérarchie UI réelle (dump P0.2, jeu 1.2.0-rc3, 2026-11-28) 🧪

Préfixe commun des dialogues : `<Dialog>/PanelCenter/MainPanel` (VerticalLayoutGroup spacing 25, ContentSizeFitter)
→ `Panel` (fond), `HUDHeading1` (titre), `Divider`, `CloseButton`, `Contents`, [`Buttons`].

### Dialogue d'édition (`HUDEditBlueprintLibraryEntryDialog`, panneau 750×490)
```
MainPanel/Contents {LayoutElement pref 700, VerticalLayoutGroup spacing 15}
  TitleGroup {LayoutElement, PAS de layout group : enfants ancrés, hauteur 100}
    LabelName            texte « Nom »
    NameInput            largeur = parent − 130 (place réservée à GAUCHE pour l'icône — vérifié sur capture)
    IconConfigurator     {HUDBlueprintIconConfigurator} 100×100, à gauche du champ Nom
      HUDBlueprintLibraryIconRenderer 50×50 : BgAndRaycast, Img0..Img3 (22×22), CollapsedImg (inactif)
      Btn0..Btn3         {Button, Image sprite=HUDIconButtonHover} 75×75 — zones cliquables des 4 slots
    FolderIcon           90×90 (inactif pour un blueprint ; inactif aussi pour un dossier avec Folder Icons)
  LabelFolder, FolderSelector (HUDDropdownControl), ReplaceTip
MainPanel/Buttons {HorizontalLayoutGroup spacing 15} : DeleteBtn, SaveAsBtn, ReplacedIndicator, ReplaceBtn, SaveBtn (HUDButton 200×60)
```
- Boutons texte natifs : `HUDButton` (`Bg` sprite `HUDButtonBase` = primaire, `HUDSecondaryButtonBase` = secondaire, `HoverIndicator`, `Text` HUDLocalizedText).
- La rangée `Buttons` est déjà pleine (3 × 200 px + espacements sur 700) : **pas de place pour 2 boutons texte de plus**.
- Avec Folder Icons, le dump « dossier » montre déjà sa `HeadingRow` (Favorite/Archived) et le configurateur actif : son postfix
  d'`InitForExisting` s'exécute **avant** le nôtre. Le dialogue est réutilisé (nom sans `(Clone)` à la 2e ouverture → pooling).

### Sélecteur (`HUDChooseBlueprintIconComponentDialog`, Contents pref 1000)
```
MainPanel/Contents {VerticalLayoutGroup spacing 15}
  AddShapeButton          {HUDIconButton} 45×45 (forme personnalisée)
  HUDHeading4Alternate    texte « Formes »   (HUDLocalizedText)
  Shapes                  {GridLayoutGroup} = UIShapeContainer : HUDMinimalPanel (fond) + 28 × HUDChooseBlueprintIconShapePrefab(Clone) 40×40
  Spacing (1)
  HUDHeading4Alternate (1) texte « Icônes »
  Icons                   {GridLayoutGroup} = UIIconContainer : HUDMinimalPanel + ~191 × HUDChooseBlueprintIconSpritePrefab(Clone) 40×40
```
→ Section P1 « Dernières utilisées » = un titre (clone de `HUDHeading4Alternate`) + une grille (clone de `Shapes` sans enfants)
insérés entre `Spacing (1)` et `HUDHeading4Alternate (1)`.

### Ressources natives utiles
- `HUDIconButton` (SPZGameAssembly) : bouton carré icône + survol + infobulle. API publique : `OnClick` (UnityEvent), `Icon` (Sprite),
  `Interactable`, `TooltipTitle` / `TooltipText` (IText), `HasTooltip`, `TooltipAlignment`. Préfab accessible via `HUDVisualizations`
  (`PrefabReference<HUDIconButton>`), ou clone d'une instance existante.
- `Globals.Resources.Icons` (`GameIcons` ScriptableObject) : contient `CopyToClipboard` (icône de copie native). **Aucune icône « coller »**
  (champs : Locked, DeleteStructure, CutSelection, AreaSelectAdd/Delete, BlueprintCreate, CopyToClipboard, BlueprintSaveToLibrary, Pipette, …).

## 8. Techniques vérifiées en jeu (P0/P1, 2026-11-28)
- Cloner une vue native (`HUDIconButton`, tuiles `HUDChooseBlueprintIconSprite` / `HUDChooseBlueprintIconShape`, `HUDLocalizedText`) :
  `Object.Instantiate` puis `IDependencyResolver.Inject(racine)` **une seule fois sur la racine** — l'injection construit aussi les
  `HUDComponent` enfants ; les injecter à nouveau lève « has already been constructed ». Les champs non sérialisés sont remis à zéro par le clone.
- Résolveur d'un dialogue : champ privé `HUDComponent.DependencyResolver` (réflexion).
- Avant de détruire un `HUDComponent` créé par nous : `Dispose()` (désinscrit des services, ex. `IUniversalShapeRenderer.OnShapeAppearanceChanged`).
- Sélecteur : sélection programmatique = `Close()` (protégé, `HUDDialog`) puis `_OnSelected.Invoke(component)` (champ privé), comme une tuile native.
  `OnSelected` est vidé à chaque libération du dialogue (`OnClear`) → se réinscrire à chaque `Show()`.
- `HUDLocalizedText.Text` (setter public) accepte un `IText` (`"clé".T()`) : pas besoin de toucher `_Translation`.
- `HUDIconButton.Interactable = false` met l'alpha à 0,08 (quasi invisible) ; le mod repose l'alpha du `CanvasGroup` racine à 0,3.
- `IGameData.IconIds` est un `IReadOnlyCollection` : utiliser `System.Linq.Enumerable.Contains`.

- 🧪 Codes de langue (`LocalizationResolver.Database.LanguageCode`, clés de `translations.json`) : formats mixtes, liste complète vérifiée (1.2.0-rc3) — `en-US`, `fr-FR`, `de-DE`, `es-ES`, `pt-BR`, `ja-JP`, `zh-Hans`, `zh-Hant`, `ko`, `tr`, `pl`, `ru`, `th`. Changer de langue écrit « Language loaded: <code> » dans `Player.log`. Une langue absente du `translations.json` d'un mod retombe sur l'anglais.
