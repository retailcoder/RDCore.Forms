# Introduction
<sup>_This document is available in [English](introduction.md)_</sup>

RDCore.Forms est la bibliothèque de formulaires de la plateforme [RDCore](https://github.com/rubberduck-vba/RDCore). Ce site s'adresse aux développeurs qui l'utilisent, et à ceux qui y contribuent.

## Ce qu'elle contient

Le paquet RDCore.Forms contient deux assemblages :

|Assemblage|Contenu|
|---|---|
|`RDCore.Forms`|Le modèle des formulaires : les classes de composants, leurs propriétés et leurs événements, les composants d'un formulaire, la lecture et l'écriture du [document RDForms](format/index.md) (en anglais), et les lecteurs qui importent un formulaire Visual Basic 6.0 ou un UserForm dans le modèle. Il n'a aucune dépendance d'interface.|
|`RDCore.Forms.Avalonia`|Les contrôles d'un formulaire, et la fenêtre construite à partir du modèle, rendue avec [Avalonia](https://avaloniaui.net).|

> [!NOTE]
> **Non implémenté.** Certaines classes intrinsèques de Visual Basic 6.0 n'ont aucun contrôle dans `RDCore.Forms.Avalonia`, et la fenêtre d'un formulaire n'en affiche aucune : voir [Controls](controls/index.md) (en anglais).

RDForms a ses propres versions de contrôles communs livrés avec Visual Basic 6.0 : [ImageList](controls/image-list.md), [ProgressBar](controls/timers-scrollbars-shapes.md#progressbar), [StatusBar](controls/status-bar.md), [TreeView](controls/tree-view.md) et [CommonDialog](controls/common-dialog.md) (en anglais). Il ne charge jamais de fichier `.ocx`. `rdc port` affiche un avertissement pour chaque contrôle d'un formulaire qu'il ne porte pas, comme un StatusBar, un TreeView ou un CommonDialog de Visual Basic 6.0.

## Comment RDCore l'utilise

Le serveur de langage de RDCore lit un formulaire dans le modèle et l'analyse, sans charger Avalonia. Le _runtime_ de RDCore exécute le code d'un formulaire; RDCore.Forms affiche le formulaire et transmet à ce code les événements de ses contrôles.

## Le modèle

Un formulaire est une [`FormDefinition`](api/RDCore.Forms.Model.FormDefinition.yml) : un composant racine, le formulaire lui-même, et les composants qui y sont placés. Chaque composant est une [`ComponentInstance`](api/RDCore.Forms.Model.ComponentInstance.yml) d'une [`ComponentClass`](api/RDCore.Forms.Model.ComponentClass.yml), comme `RDForms.CommandButton`, avec les propriétés qui lui sont attribuées. Les classes vers lesquelles les contrôles intrinsèques de Visual Basic 6.0 sont portés sont dans [`ComponentClasses`](api/RDCore.Forms.Model.ComponentClasses.yml), et leurs propriétés dans [`Properties`](api/RDCore.Forms.Model.Properties.yml).

Ce qu'un formulaire définit et que le modèle n'a pas est conservé tel qu'il a été écrit : une propriété, sous forme de [`UnmodelledProperty`](api/RDCore.Forms.Model.UnmodelledProperty.yml), et un composant d'une classe que le modèle n'a pas, comme un contrôle ActiveX, sous forme de [`UnmodelledComponent`](api/RDCore.Forms.Model.UnmodelledComponent.yml).

## État du projet

RDCore.Forms est en développement **pré-alpha**. Le paquet RDCore.Forms est sur [nuget.org](https://www.nuget.org/packages/RDCore.Forms) en préversion : [Démarrer](getting-started.fr.md) l'installe, ou le compile à partir des sources.

---
[ACCUEIL](index.fr.md) • [HOME](index.md) | BIENVENUE • [WELCOME](introduction.md) | [DÉMARRER](getting-started.fr.md) • [GET STARTED](getting-started.md) | [IMPORTER](import/vb6.fr.md) • [IMPORT](import/vb6.md) | [CONTROLS](controls/index.md) | [FORMAT](format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)

---
