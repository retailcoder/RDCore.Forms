# Disposition
<sup>_This document is available in [English](layout.md)_</sup>

En MS-VBA, un contrôle reste à ses `Left` et `Top`, et c'est le code du `Resize` du formulaire qui le déplace. Dans RDForms, le formulaire place lui-même ses contrôles : chaque contrôle indique les côtés auxquels il se tient, ou un panneau dispose les contrôles qu'il contient. Ni l'un ni l'autre ne demande de code.

Tout ceci concerne un formulaire au format [2026.1](../format/index.md#20261) (en anglais). Les longueurs sont en pixels.

|Pour obtenir|Utilisez|
|---|---|
|Un contrôle qui reste où il est|`Left` et `Top`, comme en MS-VBA|
|Un bouton qui reste dans le coin, ou une zone qui s'agrandit avec le formulaire|[`Anchor` et `Margin`](#anchor-et-margin)|
|Une barre d'outils ou une barre d'état le long de tout un bord|[`Dock`](#dock)|
|Un formulaire qui ne devient pas plus petit que ses contrôles|[`MinWidth` et `MinHeight`](#la-taille-du-formulaire)|
|Une rangée de boutons, des étiquettes à côté de leurs zones, et d'autres groupes|[Un panneau](#les-panneaux)|

## Anchor et Margin

`Anchor` nomme les côtés du formulaire auxquels un contrôle se tient. `Margin` indique à quelle distance il en est.

```xml
<Form xmlns="https://rubberduckvba.ca/schemas/2026.1/rdforms" Name="NotesForm" Caption="Notes" Width="480" Height="320">
  <TextBox Name="txtNotes" MultiLine="True" Anchor="Left, Top, Right, Bottom" Margin="8, 8, 8, 60" />
  <CommandButton Name="cmdOK" Caption="OK" Anchor="Right, Bottom" Margin="0, 0, 20, 20" />
</Form>
```

|L'intérieur du formulaire|`txtNotes`|`cmdOK`|
|---|---|---|
|480 x 320|À 8, 8, et 464 x 252|À 364, 268|
|600 x 400|À 8, 8, et 584 x 332|À 484, 348|

|`Anchor`|Quand le formulaire change de taille, le contrôle|
|---|---|
|`Left, Top`, par défaut|Reste où il est.|
|`Right`|Garde sa largeur et sa distance du côté droit.|
|`Left, Right`|Garde les deux distances : il s'élargit ou se rétrécit.|
|`None`|Garde son centre à la même distance du milieu. Sans `Left`, il est centré.|

`Top` et `Bottom` font de même pour la hauteur. Un Frame, un PictureBox ou une page est pour ses contrôles ce que le formulaire est ici.

`Margin` est un seul nombre pour quatre distances égales, comme `Margin="8"`, ou les quatre, dans l'ordre gauche, haut, droite, bas. Pour chaque côté auquel le contrôle se tient, écrivez la distance dans `Margin` et omettez `Left` et `Top` :

- Un `Left` écrit l'emporte sur la distance de gauche de la marge. Il l'emporte aussi sur celle de droite, pour un contrôle qui se tient à droite seulement.
- Pour un contrôle qui se tient aux deux côtés, un `Width` écrit l'emporte sur la distance de droite.

## Dock

Un contrôle qui a un `Dock` occupe tout un bord du formulaire, et garde sa propre épaisseur.

```xml
<Form xmlns="https://rubberduckvba.ca/schemas/2026.1/rdforms" Name="EditorForm" Caption="Editor" Width="480" Height="320">
  <PictureBox Name="picTools" Dock="Top" Height="40" />
  <StatusBar Name="StatusBar1" />
  <TextBox Name="txtNotes" MultiLine="True" Anchor="Left, Top, Right, Bottom" />
</Form>
```

`Dock` vaut `None`, `Top`, `Bottom`, `Left` ou `Right`. Un StatusBar est au bas sauf indication contraire, et tout autre contrôle n'est à aucun bord.

- Le premier de ces contrôles dans le document est le plus à l'extérieur. Ici, la barre d'outils est au-dessus de tout le reste.
- Ce qu'ils laissent est la place des autres. `txtNotes` se tient aux quatre côtés de cette place, donc il la remplit : il est à 0, 40, et mesure 480 x 256. Masquez la barre d'outils, et il prend sa place.
- Ils ne déplacent pas un contrôle qui a un `Left` et un `Top` : un contrôle à 0, 0 est derrière la barre d'outils, ou par-dessus. Utilisez `Margin` pour garder un contrôle à côté d'eux.
- Leurs `Anchor` et `Margin` sont conservés et n'ont aucun effet.

Tout contrôle qui a une place et une taille peut avoir un `Dock`, dans tout conteneur sauf un [StackPanel ou un WrapPanel](#stackpanel). `Dock` a les nombres du `Align` de VB6, qu'un formulaire RDForms n'a pas. Pour un formulaire VB6 qui n'est pas porté, voir [An aligned PictureBox](containers.md#an-aligned-picturebox) (en anglais).

## La taille du formulaire

`MinWidth`, `MinHeight`, `MaxWidth` et `MaxHeight` d'un formulaire arrêtent l'utilisateur comme le code. 0, la valeur par défaut, veut dire aucune limite. Le code qui demande une taille au-delà d'une limite obtient la limite, sans erreur.

Dans le document, ces propriétés mesurent l'intérieur du formulaire, comme le font `Width` et `Height`. Dans le code, toutes mesurent la fenêtre entière. Ceci empêche un formulaire de devenir plus petit qu'à son ouverture :

```vb
Private Sub Form_Load()
    Me.MinWidth = Me.Width
    Me.MinHeight = Me.Height
End Sub
```

## Resize

`Form_Resize` est déclenché une fois pour chaque changement de taille du formulaire, après la disposition : chaque contrôle est à sa place finale, et rien ne bouge ensuite pour défaire ce que fait le gestionnaire. La plupart des formulaires n'en ont pas besoin. Pour l'ordre complet, voir [The order of the layout and Resize](form-events.md#the-order-of-the-layout-and-resize) (en anglais).

## Les panneaux

Un panneau est un conteneur qui place les contrôles qu'il contient. Il ne dessine rien à moins d'avoir un `BackColor`, et peut être dans un autre panneau.

|Panneau|Place ses contrôles|À prendre pour|
|---|---|---|
|[`StackPanel`](#stackpanel)|L'un après l'autre, vers le bas ou en travers|Une rangée de boutons, une colonne de cases à cocher|
|[`WrapPanel`](#wrappanel)|De même, avec une nouvelle ligne quand l'une est pleine|Beaucoup de petits contrôles dans une largeur qui change|
|[`DockPanel`](#dockpanel)|Sur ses bords, selon leur `Dock`|Des barres autour du reste d'un formulaire|
|[`GridPanel`](#gridpanel)|En rangées et en colonnes|Des étiquettes à côté de leurs zones|

- Un panneau a `Anchor`, `Margin`, `Dock`, `Width` et `Height`, comme un contrôle. Il ne prend pas la taille de son contenu : sans taille, il mesure 288 x 192. Ce qui dépasse son bord n'est pas affiché.
- `Padding` est la distance à l'intérieur de son bord, écrite comme un `Margin`. `Spacing`, d'un StackPanel et d'un WrapPanel, est la distance entre deux contrôles.
- Un contrôle masqué ne prend aucune place, et les autres se resserrent.

### StackPanel

Deux boutons qui restent dans le coin de leur formulaire, à 8 pixels l'un de l'autre :

```xml
<StackPanel Orientation="Horizontal" Spacing="8" Width="200" Height="32" Anchor="Right, Bottom" Margin="0, 0, 12, 12">
  <CommandButton Name="cmdOK" Caption="OK" />
  <CommandButton Name="cmdCancel" Caption="Cancel" />
</StackPanel>
```

`Orientation` est `Vertical` par défaut : de haut en bas. L'ordre est celui du document. Le panneau ne lit le `Anchor` d'un contrôle qu'en travers de la pile : dans une pile verticale, `Anchor="Left, Right"` donne au contrôle la largeur du panneau, et `Anchor="None"` le centre. Les `Left`, `Top` et `Dock` d'un contrôle n'y ont aucun effet.

### WrapPanel

```xml
<WrapPanel Spacing="8" Padding="8" Height="88" Anchor="Left, Top, Right">
  <CheckBox Name="chkOpen" Caption="Open" Width="96" />
  <CheckBox Name="chkPaid" Caption="Paid" Width="96" />
  <CheckBox Name="chkLate" Caption="Late" Width="96" />
  <CheckBox Name="chkClosed" Caption="Closed" Width="96" />
</WrapPanel>
```

Dans un formulaire de 480 de large, les quatre cases sont sur une ligne. Dans un formulaire de 320 de large, la quatrième commence une deuxième ligne. Une ligne est aussi haute que son contrôle le plus haut. La hauteur du panneau lui-même ne change pas : laissez la place des lignes dont il peut avoir besoin.

### DockPanel

Il fonctionne comme un formulaire dont des contrôles ont un `Dock` (voir [Dock](#dock)), pour une partie d'un formulaire, ou autour d'une grille.

### GridPanel

`ColumnWidths` et `RowHeights` énumèrent les colonnes et les rangées, séparées par des virgules :

|Écrit|La colonne a|
|---|---|
|`96`|96 pixels de large.|
|`Auto`|La largeur de son plus grand contrôle, avec ses marges.|
|`*`|Ce que les autres laissent. Deux `*` se le partagent également, et `2*` prend deux parts.|

`GridColumn` et `GridRow` d'un contrôle nomment sa cellule, à partir de 0, la valeur par défaut. Dans sa cellule, un contrôle est placé par son `Anchor` et son `Margin`, comme dans un formulaire. Pour remplir la largeur de la cellule, il lui faut `Anchor="Left, Top, Right"`. Une cellule peut contenir plusieurs contrôles, ou un panneau.

### Un StatusBar et une grille

Dans un formulaire qui a des rangées, ou dans une grille, la dernière rangée s'arrête où commence un StatusBar placé au bas, et prend sa place tant que la barre est masquée. Tout autre contrôle qui a un `Dock` n'est dans aucune cellule non plus, et recouvre les rangées et les colonnes à son bord. Pour le garder à côté d'elles, mettez-le avec la grille dans un DockPanel, le contrôle en premier.

### Un panneau sans nom

Un panneau d'un document n'a souvent aucun `Name`, et c'est normal. Il ne fait que disposer des contrôles, et votre code ne le voit jamais : il n'est pas dans `Controls`, et les contrôles qu'il contient appartiennent au formulaire ou au Frame qui l'entoure, qui est leur `Container`. Il n'a ni couleur, ni police, ni `Visible`, ni `Enabled` à lui.

Donnez un nom au panneau quand votre code doit le masquer, le colorer ou y ajouter des contrôles. Il est alors le `Container` des contrôles qu'il contient.

## Un formulaire de saisie

Deux zones pour un nom et une ville, une zone de notes qui prend la hauteur qui reste, deux boutons et une barre d'état :

```xml
<Form xmlns="https://rubberduckvba.ca/schemas/2026.1/rdforms" Name="CustomerForm" Caption="Customer" Width="400" Height="300" MinWidth="320" MinHeight="240" DefaultButtonName="cmdOK" CancelButtonName="cmdCancel">
  <DockPanel Anchor="Left, Top, Right, Bottom">
    <StatusBar Name="StatusBar1">
      <StatusBar.Items>
        <StatusBarItem Name="message" Caption="Ready" Spring="True" />
      </StatusBar.Items>
    </StatusBar>
    <GridPanel Anchor="Left, Top, Right, Bottom" Padding="12" ColumnWidths="Auto, *" RowHeights="Auto, Auto, *, Auto">
      <Label Name="lblName" Caption="Name" Width="56" Margin="0, 4, 8, 0" />
      <TextBox Name="txtName" GridColumn="1" Anchor="Left, Top, Right" Margin="0, 0, 0, 8" />
      <Label Name="lblCity" Caption="City" Width="56" GridRow="1" Margin="0, 4, 8, 0" />
      <TextBox Name="txtCity" GridRow="1" GridColumn="1" Anchor="Left, Top, Right" Margin="0, 0, 0, 8" />
      <Label Name="lblNotes" Caption="Notes" Width="56" GridRow="2" Margin="0, 4, 8, 0" />
      <TextBox Name="txtNotes" GridRow="2" GridColumn="1" MultiLine="True" Anchor="Left, Top, Right, Bottom" Margin="0, 0, 0, 12" />
      <StackPanel GridRow="3" GridColumn="1" Orientation="Horizontal" Spacing="8" Width="200" Height="32" Anchor="Top, Right">
        <CommandButton Name="cmdOK" Caption="OK" />
        <CommandButton Name="cmdCancel" Caption="Cancel" />
      </StackPanel>
    </GridPanel>
  </DockPanel>
</Form>
```

|L'intérieur du formulaire|Les trois zones ont|`txtNotes` a|Les boutons|
|---|---|---|---|
|400 x 300|312 de large|144 de haut|À droite, 12 pixels au-dessus de la barre|
|600 x 450|512 de large|294 de haut|De même|

Rien dans le code ne concerne la disposition :

```vb
Private Sub cmdOK_Click()
    If Len(txtName.Value) = 0 Then
        StatusBar1.Items("message").Caption = "Entrez un nom."
        txtName.SetFocus
        Exit Sub
    End If
    Me.Hide
End Sub

Private Sub cmdCancel_Click()
    Unload Me
End Sub
```

## Déplacer un contrôle par le code

`Left`, `Top`, `Width` et `Height` donnent toujours l'endroit où est le contrôle. **`Left` et `Top` se comptent à partir du coin de ce qui contient directement le contrôle :** le formulaire, le Frame, le panneau à l'intérieur de son `Padding`, ou la cellule de la grille. C'est vrai d'un panneau sans nom aussi. Dans le formulaire plus haut, `lblName.Left` et `txtName.Left` valent tous deux 0, dans deux colonnes : le même `Left` n'aligne pas deux contrôles de cellules différentes.

|Le contrôle est|`Left`, `Top`|`Width`, `Height`|
|---|---|---|
|Dans un formulaire, un Frame, un PictureBox, une page, un DockPanel ou un GridPanel|Changés|Changés|
|Dans un StackPanel ou un WrapPanel|Erreur 387|Changés|
|Au bord du haut ou du bas, par `Dock`|`Left` est l'erreur 387, et `Top` ne change rien|`Width` est l'erreur 387, et `Height` est changé|
|Au bord de gauche ou de droite, par `Dock`|`Top` est l'erreur 387, et `Left` ne change rien|`Height` est l'erreur 387, et `Width` est changé|

```vb
cmdOK.Left = 100                            ' Le bouton y va, et garde sa distance à partir de là
cmdOK.Width = 120                           ' Tenu à droite, il s'élargit vers la gauche
cmdOK.Anchor = AnchorRight + AnchorBottom   ' Rien ne bouge avant que le formulaire change de taille
cmdOK.Margin.Right = 20                     ' Le bouton va à 20 pixels du côté droit
txtCity.GridRow = 2                         ' La zone va dans une autre cellule
StatusBar1.Dock = DockTop
```

- Un contrôle que le code déplace se tient à ses côtés à partir de sa nouvelle place.
- `cmdOK.Margin = 8` donne les quatre distances, et `cmdOK.Margin = "0, 0, 20, 20"` aussi.
- Pour un contrôle dont le `Left` est dans le document ou a été donné par le code, la distance de gauche de `Margin` n'a aucun effet, et il en va de même pour `Top`. Le code qui change `Anchor`, `Dock` ou `Container` ne donne ni l'un ni l'autre.
- Sans un tel `Left`, un contrôle qui se tient à gauche lit dans `Margin` sa distance à ce côté, et il en va de même pour `Top`. `cmdOK.Margin = 2` place un contrôle qui n'a ni l'un ni l'autre à 2 pixels de chaque côté auquel il se tient.
- `Set cmdOK.Container = Frame1` garde les `Left`, `Top` et la taille du contrôle, qui se comptent alors à partir du Frame. Dans un StackPanel, le contrôle va en dernier.
- `StackPanel1.Controls.Add` ajoute un contrôle à la fin d'un panneau qui a un nom. Dans un GridPanel, il va dans la première cellule.

---
[ACCUEIL](../index.fr.md) • [HOME](../index.md) | [BIENVENUE](../introduction.fr.md) • [WELCOME](../introduction.md) | [DÉMARRER](../getting-started.fr.md) • [GET STARTED](../getting-started.md) | [IMPORTER](../import/vb6.fr.md) • [IMPORT](../import/vb6.md) | [CONTROLS](index.md) | [FORMAT](../format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)

---
