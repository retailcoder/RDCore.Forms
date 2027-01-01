# Introduction
<sup>_Ce document est disponible en [français](introduction.fr.md)_</sup>

RDCore.Forms is the form library of the [RDCore](https://github.com/rubberduck-vba/RDCore) platform. This site is for the developers who use it, and for those who contribute to it.

## What it holds

The RDCore.Forms package holds two assemblies:

|Assembly|What it holds|
|---|---|
|`RDCore.Forms`|The form model: the classes of components, their properties and events, the components of a form, the reader and writer of the [RDForms document](format/index.md), and the readers that import a Visual Basic 6.0 form or a UserForm into the model. It has no UI dependency.|
|`RDCore.Forms.Avalonia`|The controls of a form, and the window built from the model, rendered with [Avalonia](https://avaloniaui.net).|

> [!NOTE]
> **Not implemented.** Some of Visual Basic 6.0's intrinsic classes have no control in `RDCore.Forms.Avalonia`, and a form's window shows none of them: see [Controls](controls/index.md).

RDForms has its own versions of common controls that shipped with Visual Basic 6.0: [ImageList](controls/image-list.md), [ProgressBar](controls/timers-scrollbars-shapes.md#progressbar), [StatusBar](controls/status-bar.md), [TreeView](controls/tree-view.md) and [CommonDialog](controls/common-dialog.md). It never loads an `.ocx`. `rdc port` warns about each control of a form that it does not port, such as a Visual Basic 6.0 StatusBar, TreeView or CommonDialog.

## How RDCore uses it

The RDCore language server reads a form into the model and analyses it, without loading Avalonia. The RDCore runtime runs the code behind a form; RDCore.Forms shows the form and raises its controls' events to that code.

## The model

A form is a [`FormDefinition`](api/RDCore.Forms.Model.FormDefinition.yml): a root component, the form itself, and the components placed in it. Each component is a [`ComponentInstance`](api/RDCore.Forms.Model.ComponentInstance.yml) of a [`ComponentClass`](api/RDCore.Forms.Model.ComponentClass.yml), such as `RDForms.CommandButton`, with the properties set on it. The classes that Visual Basic 6.0's intrinsic controls port to are in [`ComponentClasses`](api/RDCore.Forms.Model.ComponentClasses.yml), and their properties in [`Properties`](api/RDCore.Forms.Model.Properties.yml).

What a form sets that the model does not have is kept as it was written: a property as an [`UnmodelledProperty`](api/RDCore.Forms.Model.UnmodelledProperty.yml), and a component of a class the model does not have, such as an ActiveX control, as an [`UnmodelledComponent`](api/RDCore.Forms.Model.UnmodelledComponent.yml).

## Project status

RDCore.Forms is in **pre-alpha** development. The RDCore.Forms package is on [nuget.org](https://www.nuget.org/packages/RDCore.Forms) as a prerelease: [Getting started](getting-started.md) installs it, or builds it from source.

---
[ACCUEIL](index.fr.md) • [HOME](index.md) | [BIENVENUE](introduction.fr.md) • WELCOME | [DÉMARRER](getting-started.fr.md) • [GET STARTED](getting-started.md) | [IMPORTER](import/vb6.fr.md) • [IMPORT](import/vb6.md) | [CONTROLS](controls/index.md) | [FORMAT](format/index.md) | 🌐 [rubberduckvba.ca](https://rubberduckvba.ca)

---
