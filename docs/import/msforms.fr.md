# Importer des formulaires MSForms (UserForms VBA)
<sup>_This document is available in [English](msforms.md)_</sup>

`MSFormsFormReader` lit un UserForm VBA, tel que le VBE l'exporte, dans le modèle des formulaires : le bloc de conception du fichier `.frm` et les données de conception que son `OleObjectBlob` cite dans le fichier `.frx`. RDCore.SDK lit le fichier `.frx`; le lecteur porte ce qu'il contient vers les classes, les membres et les unités de RDForms. Il ne fait que lire : rien n'écrit de UserForm.

## Lire

|Méthode|Lit|
|---|---|
|`ReadFile(path, encoding)`|Un fichier `.frm`, et le fichier `.frx` que son `OleObjectBlob` cite dans le même dossier, le nom étant comparé sans égard à la casse.|
|`Read(text, companion)`|Le texte d'un fichier `.frm`, et les octets de son fichier `.frx`, ou aucun.|
|`Read(text, design)`|Le texte d'un fichier `.frm`, et ses données de conception telles que `MSFormsReader` de RDCore.SDK les a lues.|

`ReadFile` lit un fichier selon sa marque d'ordre des octets, ou en UTF-8 quand ses octets sont du UTF-8 valide, et sinon en Windows-1252, sauf s'il reçoit un autre encodage. Un nom cité qui est un chemin absolu, ou qui contient un NUL, n'est pas lu.

## Le résultat

Une lecture retourne un `MSFormsFormImport` :

|Membre|Contient|
|---|---|
|`Form`|Le formulaire, un `RDForms.Form`, ou `null` quand le fichier ne contient aucun UserForm.|
|`ModuleText`, `ModuleLine`|Le code qui suit le bloc de conception (ses lignes `Attribute` comprises), et la ligne où il commence.|
|`Diagnostics`|Ce que l'importation signale : ce qui concerne le formulaire, puis ses contrôles dans l'ordre où le formulaire les enregistre.|

`FormXaml.Write` et `WritePorted` écrivent le formulaire avec `Theme="Light"`, pour qu'il ait la même apparence qu'en tant que UserForm. Voir [Theme](../controls/index.md#theme).

## Les classes

Chaque classe MSForms est lue comme la classe RDForms que lui donne la table de portage MSForms : un `TextBox` est un `RDForms.TextBox`, et un `UserForm` un `RDForms.Form`. Un `ScrollBar` est un `RDForms.ScrollBar` avec son `Orientation`; avec `fmOrientationAuto`, une barre de défilement plus large que haute est horizontale. Les contrôles d'un Frame ou d'une page y sont placés.

## Le formulaire lu

Le formulaire est dans le format [2026.1](../format/index.md#20261), avec l'image que MS-VBA donne au UserForm :

- Dans chaque conteneur, les ListBox sont au-dessus des Frame et des MultiPage, et ceux-ci au-dessus des autres contrôles. Dans chacun de ces trois groupes, le dernier contrôle que le UserForm enregistre est au-dessus.
- Les `Controls` du formulaire sont dans l'ordre de création des contrôles, comme dans MS-VBA. Si le document les donne dans un autre ordre, chaque contrôle a un `ControlsIndex`.
- `DefaultButtonName` et `CancelButtonName` nomment le premier bouton dont `Default` ou `Cancel` est True.
- Un contrôle ne définit sa police, ses couleurs et son `RightToLeft` que s'ils diffèrent de ceux de son conteneur. Une police a la taille à laquelle elle est dessinée.

## Les valeurs

|MSForms|RDForms|
|---|---|
|`Left`, `Top`, `Width`, `Height`, en points|Les mêmes, en pixels (1/96 de pouce, 0,75 point). La taille du formulaire est celle de sa zone cliente, d'après les `ClientWidth` et `ClientHeight` du fichier `.frm` en twips (15 par pixel); son code lit celle de la fenêtre entière.|
|`ControlTipText`|`ToolTipText`.|
|Le `BorderStyle` d'un UserForm|`InsideBorderStyle`, que le formulaire garde sans le dessiner.|
|`TextAlign`|`Alignment`, avec les valeurs de VB : gauche 0, droite 1, centre 2.|
|Le `Text` d'un TextBox, d'un ComboBox et d'une ListBox|`Value`. Le `Value` d'un TextBox garde son nom.|
|Le `Value` d'une ListBox|`SelectedValue`, la [valeur de l'élément sélectionné](../controls/lists.md#the-bound-value). Un `Value` dans le fichier du concepteur est conservé sous forme de texte : le fichier d'un formulaire ne sélectionne aucun élément.|
|Le `Value` d'un ComboBox|`Value`, son texte, y compris dans le fichier du concepteur.|
|Le `Style` d'un ComboBox|`DropDownStyle`.|
|L'`Alignment` d'un CheckBox et d'un OptionButton|`CheckAlign` : `fmAlignmentLeft` (0) vaut 1, et `fmAlignmentRight` (1) vaut 0.|
|Un CheckBox, un OptionButton ou une Image|Les valeurs par défaut de MSForms, quand le fichier n'en enregistre pas : une légende qui passe à la ligne, et une Image opaque, à bordure plate, qui ne prend pas la taille de son image.|
|Le `Style` et le `Value` d'un MultiPage et d'un TabStrip|`TabStyle` et `SelectedIndex`.|
|Le `MultiSelect` d'une ListBox|`SelectionMode`, avec les mêmes valeurs.|
|Un ToggleButton|Un `RDForms.ToggleButton`. Son `Value` vaut True quand le formulaire enregistre 1, et False quand il enregistre 0 ou rien.|
|Un SpinButton|Un `RDForms.SpinButton`, avec ses `Value`, `Min`, `Max`, `SmallChange`, `Orientation` et `Delay`.|
|Un MultiPage|Un `RDForms.MultiPage`. Chacune de ses pages est un `RDForms.Page`, avec le `Caption` de son onglet et les contrôles qu'elle contient; une page remplit son MultiPage, donc sa propre taille n'est pas gardée.|
|Un TabStrip|Un `RDForms.MultiPage` avec une page vide pour chacun de ses `Tabs`, dans leur ordre : le nom de chaque onglet, son `Caption` avec son `Accelerator`, son `ControlTipText` comme `ToolTipText`, son `Tag`, son `Enabled` et son `Visible`.|
|`Caption` et `Accelerator`|`Caption`, chaque `&` littéral étant doublé et un `&` étant placé devant la première lettre qui correspond à `Accelerator`. La légende d'un formulaire est gardée telle quelle.|
|`SpecialEffect`|`Appearance` : plat (0) devient 0, et enfoncé (2) devient 1 (3D). Les effets Raised (1), Etched (3) et Bump (6) deviennent 2, 3 et 4. Un Label et une Image les dessinent; un TextBox, une ListBox, un ComboBox et un formulaire les gardent et dessinent leur bordure de la même façon. Un TextBox, un Label ou une Image dont l'effet n'est pas plat prend le `BorderStyle` 1, car MSForms dessine l'effet quand `BorderStyle` vaut 0. Un Frame est dessiné gravé.|
|Le `PictureSizeMode` d'une Image|Gardé : Clip, Stretch et Zoom.|
|`Picture`, `MouseIcon`|Les octets de l'image. Un CommandButton qui a une image est graphique (`ButtonStyle` 1), puisque MSForms montre toujours son image.|
|`BackColor`, `ForeColor`, `Font`, `MousePointer`, `Enabled`, `Visible`, `TabIndex`, `TabStop`, `Tag` et les membres du même nom|Copiés.|
|`ColumnCount` et `ColumnWidths` d'une liste qui a plus d'une colonne, ou une largeur|`Columns`, nommées `Column1`, `Column2` et ainsi de suite. Une largeur de 0 cache une colonne, et les colonnes sans largeur se partagent ce que les autres laissent. Un `ColumnCount` de -1 est signalé, et gardé sous forme de texte.|
|`BoundColumn`, `TextColumn` d'une telle liste|`ValueMember` et `DisplayMember` : `Column2` pour 2. Un `TextColumn` de -1 n'en donne aucun. 0, l'index de la rangée, est signalé, et gardé sous forme de texte.|
|`ControlSource`, `RowSource`|Gardés sous forme de texte, dans les mêmes membres. Rien ne les résout, et chacun est signalé.|

Une valeur n'est affectée que si elle diffère de la valeur par défaut de la classe RDForms.

> [!NOTE]
> **Non implémenté.** Une image en métafichier est gardée mais pas dessinée. `Zoom` et `IMEMode` ne sont pas implémentés : un formulaire ou un contrôle qui en affecte un autre que sa valeur par défaut le garde sous forme de texte, avec un diagnostic.

## Ce qui est gardé, signalé et laissé de côté

Une lecture ne lève pas d'exception pour ce que contient un fichier. Une propriété que le modèle n'a pas est gardée comme `UnmodelledProperty`. Elle est signalée comme `UnmodelledProperty`, une fois pour chaque propriété d'un formulaire ou d'un contrôle, quand MSForms la déclare pour la classe, ou pour `Control`, et que sa valeur n'est pas celle que le concepteur de formulaires donne à un nouveau. Dans le bloc de conception, chaque ligne gardée est signalée, sauf `TypeInfoVer`, propre au VBE, et `ShowModal`, que `rdc port` applique au `Show` du formulaire.

Les valeurs du concepteur, qui ne sont pas toujours les valeurs par défaut du format de fichier (un nouveau ComboBox enregistre `MatchEntry` 1, alors que la valeur par défaut du format est 2), sont :

|Valeur par défaut|Propriétés|
|---|---|
|False|`ColumnHeads`, `Locked`, `PictureTiling`, `TripleState`.|
|True|`AutoWordSelect`, `HideSelection`, `IntegralHeight`, `ProportionalThumb`, `SelectionMargin`, `WordWrap`.|
|0|`BorderStyle`, `Cycle`, `PictureSizeMode`, `ListStyle`, `EnterFieldBehavior`, `DragBehavior`, `TransitionEffect`, `TransitionPeriod`, `ScrollBars`, `ScrollLeft`, `ScrollTop`, `ScrollWidth`, `ScrollHeight`, `IMEMode`, `VerticalScrollBarSide`.|
|1|`Alignment`, `BoundColumn`, `ColumnCount`, `DropButtonStyle`.|
|Autres|`PictureAlignment` 2, `ShowDropButtonWhen` 2, `KeepScrollBarsVisible` 3, `PicturePosition` 7, `Delay` 50, `Zoom` 100, `TextColumn` -1, `GroupName` vide, le `BorderColor` `&H80000012&` d'un Frame.|

Une propriété que ce tableau ne nomme pas est signalée quand les données de conception l'enregistrent. Les `ScrollWidth` et `ScrollHeight` d'une Page ne sont signalés que quand les données les enregistrent.

|Diagnostic|Gravité|Ce que fait le lecteur|
|---|---|---|
|`NoDesignerBlock`, `NotAUserForm`|Error|Aucun formulaire.|
|`MalformedLine`|Warning|La ligne est laissée de côté.|
|`MissingCompanion`, `UnreadableDesignerData`|Warning|Le formulaire est lu à partir de son seul bloc de conception, sans contrôles.|
|`UnmodelledClass`|Information|Le contrôle est gardé comme `UnmodelledComponent`, sans texte : ses données de conception sont binaires. Les contrôles qu'il contient sont laissés de côté.|
|`InvalidValue`|Warning|Une valeur que la propriété RDForms ne peut pas contenir, comme une couleur hors des couleurs OLE, ou un `Caption`, un `StartUpPosition`, un `Tag` ou un rectangle client illisible du bloc de conception, est gardée sous forme de texte.|
|`ValueNotPorted`|Warning|Une valeur sans équivalent RDForms, comme le `SpecialEffect` en relief d'un Frame, ou l'image d'un CheckBox ou d'un OptionButton, est gardée sous forme de texte.|
|`NotImplemented`|Warning|Un `Zoom` ou un `IMEMode` autre que sa valeur par défaut est gardé sous forme de texte.|
|`MetafilePicture`|Warning|L'image est gardée mais pas dessinée.|
|`AcceleratorNotInCaption`|Warning|La légende n'a pas de touche d'accès.|
|`UnmodelledProperty`|Warning|Une propriété que RDForms n'a pas est gardée sous forme de texte et n'a aucun effet.|
|`UnresolvedDataSource`|Warning|Le `ControlSource` ou le `RowSource` est gardé sous forme de texte. Son `Port` est le diagnostic de portage RDC40007.|

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](vb6.fr.md) • [IMPORT](vb6.md) | [CONTROLS](../controls/index.md) | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)
