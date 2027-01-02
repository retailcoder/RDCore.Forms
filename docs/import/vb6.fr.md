# Importer des formulaires VB6
<sup>_This document is available in [English](vb6.md)_</sup>

[`VB6FormReader`](../api/RDCore.Forms.Import.VB6.VB6FormReader.yml) lit les fichiers de conception d'un projet Visual Basic 6.0 dans le modèle des formulaires : les formulaires (`.frm`), les contrôles utilisateur (`.ctl`) et les pages de propriétés (`.pag`), avec les fichiers binaires associés qu'ils citent (`.frx`, `.ctx`, `.pgx`). Il ne fait que lire : rien n'écrit de fichier de conception.

## Lire

|Méthode|Lit|
|---|---|
|`ReadFile(path, options)`|Un fichier de conception, et chaque fichier associé qu'il cite, dans le dossier du fichier de conception, le nom étant comparé sans égard à la casse.|
|`Read(text, companion, options)`|Le texte d'un fichier de conception, et les octets de son fichier associé, ou aucun.|

`ReadFile` lit un fichier selon sa marque d'ordre des octets, ou en UTF-8 quand ses octets sont du UTF-8 valide. Tout autre fichier, et le texte d'un fichier associé, est en Windows-1252, sauf si [`VB6ImportOptions.Encoding`](../api/RDCore.Forms.Import.VB6.VB6ImportOptions.yml) indique un autre encodage.

Une classe de la bibliothèque `VB` de VB6 est lue comme la classe RDForms du même nom : `Begin VB.TextBox Text1` est un `RDForms.TextBox`. Un `HScrollBar` et un `VScrollBar` sont un `RDForms.ScrollBar`, avec une `Orientation` de 1 (horizontale) et de 0 (verticale).

L'ImageList de MSComctlLib (MSCOMCTL.OCX) est lue comme un `RDForms.ImageList` : `Begin MSComctlLib.ImageList ImageList1`. Son sac `Images` devient ses `ListImages` : l'image de chaque sac `ListImage`, lue dans le fichier compagnon, avec sa `Key` comme `Name` et son `Object.Tag` comme `Tag`. Une `Key` qu'une autre image a déjà, sans égard à la casse, est signalée et conservée sous forme d'`UnmodelledProperty`, et l'image n'a pas de `Name`. Un sac `Images` dont une partie ne peut pas être lue est signalé, et conservé en entier sous forme d'`UnmodelledProperty`; l'ImageList n'a alors aucune image.

Une ProgressBar de MSComctlLib ou de ComctlLib (COMCTL32.OCX) est lue comme un `RDForms.ProgressBar`. Son `Orientation` de 0 (horizontale) vaut 1 dans RDForms, et celle de 1 (verticale) vaut 0. Son `Scrolling` est conservé sous forme d'`UnmodelledProperty` : la barre de RDForms est toujours continue. Les autres classes des deux bibliothèques sont conservées sous forme de texte.

Les UserControls du projet qu'un formulaire place, comme `Begin Project1.Gauge Gauge1`, sont lus comme des composants lorsque `VB6ImportOptions.Classes` contient leurs classes : voir [UserControls](../controls/usercontrols.md). Sans elles, chacun est conservé sous forme de texte.

`ReadFile` ne lit un fichier associé que dans le dossier du fichier de conception. Un nom cité qui est un chemin absolu, comme un chemin réseau, n'est pas lu, ni un nom qui contient un NUL : chacun est signalé comme un fichier associé introuvable.

## Le résultat

Une lecture retourne un [`VB6FormImport`](../api/RDCore.Forms.Import.VB6.VB6FormImport.yml) :

|Membre|Contient|
|---|---|
|`Form`|Le formulaire, ou `null` quand le fichier n'en contient aucun.|
|`ModuleText`, `ModuleLine`|Le code qui suit la partie de conception (ses lignes `Attribute` comprises), et la ligne où il commence.|
|`UnmodelledHeader`|Les lignes d'en-tête qui ne désignent aucune bibliothèque de contrôles que le formulaire liste, telles qu'elles ont été lues.|
|`UnmodelledRoot`|Un bloc racine qui n'est pas celui d'un formulaire, conservé sous forme de texte.|
|`Diagnostics`|Ce que l'importation signale, dans l'ordre des lignes concernées.|

`FormXaml.Write` et `WritePorted` écrivent le formulaire avec `Theme="Light"`, pour qu'il ait la même apparence qu'en VB6. Un formulaire VB6 qui n'est pas porté n'a pas de `Theme` et est clair. Voir [Theme](../controls/index.md#theme).

## Ce qui est conservé, signalé ou omis

Une lecture ne lève pas d'exception à cause du contenu d'un fichier. Elle conserve sous forme de texte ce que le modèle ne peut pas contenir, et le signale :

|Diagnostic|Gravité|Ce que fait le lecteur|
|---|---|---|
|`NoDesignerBlock`|Erreur|Aucun formulaire.|
|`NotAFormRoot`|Erreur|Aucun formulaire. Le bloc racine est conservé sous forme de texte (`UnmodelledRoot`), et les lignes d'en-tête sont omises.|
|`NamelessComponent`|Avertissement (Erreur pour la racine)|Le bloc est conservé sous forme de texte.|
|`NestingTooDeep`|Avertissement|Un bloc imbriqué au-delà de 2 500 niveaux (`MaxNestingDepth`, racine comprise) est conservé sous forme de texte, avec son contenu.|
|`MalformedLine`|Avertissement|La ligne est omise.|
|`UnbalancedBlock`|Avertissement|Un `BeginProperty` resté ouvert se termine au `End` de son bloc; un `Begin` resté ouvert se termine avec le fichier.|
|`UnmatchedEnd`|Avertissement|Un `EndProperty` qui ne ferme rien est omis.|
|`InvalidValue`|Avertissement|La propriété est conservée sous forme d'`UnmodelledProperty` : une valeur qu'elle ne peut pas contenir, un nombre hors de la plage de son type, ou un `Index` qui n'est pas un nombre de 0 à 32767.|
|`MissingCompanion`, `MissingRecord`|Avertissement|La propriété garde sa valeur par défaut, et sa citation est conservée sous forme d'`UnmodelledProperty`.|
|`MisplacedComponent`|Avertissement|Un composant placé dans un autre qui ne peut pas le contenir est placé dans le conteneur englobant le plus proche qui le peut, à sa position écrite; un contrôle écrit à l'intérieur d'un Timer est plutôt placé au `Left` et au `Top` du Timer ajoutés aux siens, comme VB6 le place.|
|`UnmodelledClass`|Information|Le composant est conservé sous forme d'`UnmodelledComponent`, avec son texte.|
|`UnmodelledProperty`|Avertissement|Une propriété ou un sac de propriétés que VB6 déclare pour la classe et que le modèle n'a pas, comme le `ControlBox` d'un formulaire, est conservé sous forme d'`UnmodelledProperty` et n'a aucun effet.|
|`UnreadLibraryReference`, `UnmodelledHeaderLine`|Information|La ligne d'en-tête est conservée dans `UnmodelledHeader`.|

Une propriété ou un sac de propriétés que le modèle n'a pas est conservé sous forme d'`UnmodelledProperty`. Il est signalé comme `UnmodelledProperty` quand VB6 le déclare comme propriété de la classe, une fois pour chaque propriété d'un composant, avec la valeur qu'écrit le fichier; un sac de propriétés est signalé sans sa valeur. Ce que seul le concepteur écrit, comme `_ExtentX` ou `LockControls`, n'est pas signalé, pas plus que le `LinkTopic` de la racine, que VB6 écrit dans chaque formulaire. VB6 n'écrit pas les valeurs par défaut dans le fichier : une telle ligne est donc signalée même si elle écrit la valeur par défaut. La ligne `VERSION` est omise. Une propriété qu'un bloc définit deux fois prend la valeur de sa dernière ligne.

## Positions et polices

Le fichier contient la position et la taille d'un contrôle en twips, quel que soit le `ScaleMode` de son conteneur, et elles sont lues en pixels, à 15 twips le pixel. La position et la taille de la racine sont celles de sa zone cliente, lues de la même façon; le code du formulaire lit celles de la fenêtre entière. Les extrémités d'un Line sont lues telles que le fichier les contient, dans l'échelle de son conteneur : en twips, sauf si le conteneur (un formulaire, un UserControl, une PropertyPage ou une PictureBox) a son propre `ScaleMode`.

Le `ScaleMode` en twips est la valeur par défaut de VB6, que ses fichiers ne contiennent pas. Le formulaire lu a le `ScaleMode` Twip sur chacun de ces composants, et un formulaire porté le garde : son dessin se mesure comme avant. Dans un [document RDForms](../format/index.md), les extrémités d'un Line placé dans un Frame sont écrites en pixels.

Un contrôle qui n'écrit aucune `Font`, sur un formulaire qui en écrit une, reçoit une copie de la police du formulaire.

## Porté dans un document RDForms

`FormXaml.WritePorted` écrit le formulaire dans le format [2026.1](../format/index.md#20261), avec l'image du formulaire VB6 :

- Les contrôles de chaque conteneur vont de celui du dessous à celui du dessus, ceux qui n'ont pas de fenêtre en premier. Avec `ControlsOrder="FrontToBack"`, les `Controls` du formulaire sont dans l'ordre du fichier VB6. Lorsqu'une boîte alignée, ou un contrôle sans fenêtre que le fichier place avant un contrôle qui en a une, oblige le portage à écrire les contrôles dans un autre ordre, chaque contrôle a un [`ControlsIndex`](../format/index.md#20261) qui garde sa place.
- Une PictureBox alignée sur un bord du formulaire occupe ce bord avec `Dock`, à la même place.
- `DefaultButtonName` et `CancelButtonName` nomment le bouton dont `Default` ou `Cancel` est True : si le fichier le dit de deux boutons, le second, comme dans VB6.
- Un contrôle n'écrit sa police, ses couleurs et son `RightToLeft` que s'ils diffèrent de ceux de son conteneur.
- Un contrôle qui est au-dessus d'une boîte alignée et au-dessous d'une autre peut être dessiné au-dessus ou au-dessous des deux, car aucun ordre du document ne garde les deux.

Lorsque le code du formulaire change l'`Align` d'un contrôle, ou la police, les couleurs ou le `RightToLeft` du formulaire ou d'un autre conteneur, donnez à `WritePorted` un [`PortedFormCode`](../api/RDCore.Forms.Porting.PortedFormCode.yml) qui le dit.

## Gestionnaires de Change et de Click

[`FormsPortMap.VB6`](../api/RDCore.Forms.Porting.FormsPortMap.yml) donne l'événement RDForms qu'un formulaire porté entend à la place de chaque gestionnaire de Change et de Click d'un contrôle VB6. Un formulaire VB6 qui n'est pas porté entend les événements propres à VB6, sous leurs noms VB6 ([Changed](../controls/form-events.md#changed)).

|VB6|RDForms|
|---|---|
|`Change()` d'une TextBox, d'une Label, d'une PictureBox, d'une barre de défilement, d'une DriveListBox ou d'une DirListBox|`Changed()` : un pour chaque changement de la valeur, par l'utilisateur ou par le code.|
|`Change()` d'une ComboBox|`Changed()`, lorsque `SelectedIndex` vaut -1 : VB6 le déclenche pour un texte saisi ou assigné, qui ne laisse aucun élément sélectionné, et un choix est un Click. Il vient aussi lorsque `RemoveItem` ou `Clear` retire le texte de l'élément sélectionné : VB6 ne déclenche aucun Change dans ce cas, de sorte qu'un `Combo1_Change` porté s'exécute là où celui de VB6 ne s'exécutait pas.|
|`Click()` d'une CheckBox|`Changed()`, qui vient une fois pour chaque changement de la valeur, comme Click.|
|`Click()` d'une OptionButton|`Changed()`, lorsque `Value` vaut True : le bouton que la sélection désactive ne déclenche aucun Click.|
|`Click()` d'une ListBox ou d'une FileListBox|`Click()`, inchangé : le contrôle le déclenche à chaque clic sur un élément, y compris l'élément déjà sélectionné, après les `Changed` et `SelectionChanged` que le clic provoque. Un `List1_Click` porté s'exécute aussi lorsque `RemoveItem` retire l'élément sélectionné : VB6 ne déclenche aucun Click dans ce cas.|
|`Click()` d'une ComboBox|`SelectionChanged()`, lorsque `SelectedIndex` n'est pas -1 : un texte saisi déclenche `SelectionChanged` lorsqu'il ne laisse aucun élément sélectionné, et VB6 ne déclenche aucun Click dans ce cas.|
|`Click()` de tout autre contrôle, y compris une DirListBox|`Click()`.|
|`Check1_Change()`, `Option1_Change()` et `List1_Change()`|Aucun événement RDForms : VB6 ne donne aucun Change à une CheckBox, à une OptionButton ni à une ListBox, de sorte que le gestionnaire ne s'exécute jamais.|

## Propriétés renommées

Un formulaire VB6 qui n'est pas porté garde les noms de VB6. Les noms propres à RDForms, dans lesquels le lecteur lit ces propriétés, ont les mêmes valeurs.

|VB6|RDForms|
|---|---|
|Le `Text` d'une TextBox, d'une ComboBox et d'une ListBox|`Value`.|
|Le `Style` d'une ComboBox|`DropDownStyle`.|
|Le `Style` d'un CommandButton, d'une CheckBox et d'une OptionButton|`ButtonStyle`.|
|L'`Alignment` d'une CheckBox et d'une OptionButton|`CheckAlign`.|
|L'`Align` d'une PictureBox, d'un contrôle Data et d'une ProgressBar|`Dock`, avec les mêmes nombres, une fois le formulaire porté.|
|Le `BorderStyle` et le `BorderWidth` d'un Shape et d'une Line|`LineStyle` et `LineWidth`.|
|Le `DrawWidth` d'une Form, d'une PictureBox et d'un UserControl|`LineWidth`.|
|L'`ItemData` d'une ListBox et d'une ComboBox|Le `Value` de chaque élément, un Long : 0 compris, lorsqu'un élément de la liste a un autre nombre. Lorsque tous les nombres sont 0, le `Value` d'un élément est son texte.|
|Le `Columns` d'une ListBox|Aucun : la ListBox de RDForms n'a pas ce nombre, et le lecteur le conserve sous forme d'`UnmodelledProperty`.|
|Le `ListIndex` et le `ListCount` d'une ListBox, d'une ComboBox, d'une DriveListBox, d'une DirListBox et d'une FileListBox|`SelectedIndex` et `ItemCount`, deux Longs.|
|Le `MultiSelect` d'une ListBox et d'une FileListBox|`SelectionMode` : Single, Multiple et Extended valent 0, 1 et 2.|

## Différences avec VB6

Les fichiers de test ont été compilés et exécutés sous VB6, et les tests vérifient ce que VB6 en a lu.

|Cas|VB6 lit|Le lecteur conserve|
|---|---|---|
|Les extrémités d'une Line en échelle utilisateur, écrites `0 0 100 50`|`-0.0124842 0 100.0125 50`|Les valeurs écrites.|
|Le `ScaleWidth` d'un formulaire, écrit `8000`|`7995`, la largeur cliente de sa fenêtre|La valeur écrite. Dans la fenêtre du formulaire, là où son `ScaleMode` est une unité, il vaut la largeur cliente ([l'échelle](../controls/drawing.md#the-scale)).|

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | IMPORTER • [IMPORT](vb6.md) | [CONTROLS](../controls/index.md) | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)

---
