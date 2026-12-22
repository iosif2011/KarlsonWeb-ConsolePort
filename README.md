# Karlson Web and Xbox Dev Mode Port

An unofficial, non-commercial fan port for preservation and learning. Karlson and its original game content are the property of Dani. I do not intend to make money from this project; it is not affiliated with or endorsed by Dani.

**Play the web build:** <https://iosif2011.github.io/KarlsonWeb-ConsolePort/>

## Repository layout

- `index.html`, `Build/`, and `TemplateData/` — GitHub Pages website files. `index.html` stays at the repository root so Pages can serve it from the repository subpath.
- `UnityProject/Karlson/` — editable Unity source project, with generated caches excluded.
- `XboxPort/` — public certificate, x64 runtime dependency, and install notes. Download the signed `.appx` from the [latest release](https://github.com/iosif2011/KarlsonWeb-ConsolePort/releases/latest).

## Open and edit the Unity project

Open `UnityProject/Karlson/` through Unity Hub. The project version is **Unity 2019.2.6f1**. Unity will rebuild its `Library` cache on first open.

Assets and scripts recovered from the supplied game files are in `Assets/`. The project includes the controller code and game code used for the WebGL and UWP ports.

## Rebuild the WebGL site

1. Open the Unity project in Unity 2019.2.6f1.
2. Choose **File → Build Settings → WebGL** and build to a temporary output folder.
3. Copy the generated loader/data files into the root `Build/` folder, preserving the existing `index.html` and `TemplateData/` branding.
4. Serve the repository root locally to check it, then push the changed static files. GitHub Pages is configured to serve the repository root.

The web build supports keyboard and mouse plus Xbox and PlayStation controller prompts. Controller behavior depends on the browser and OS gamepad mapping.

## Xbox Dev Mode build

The signed x64 UWP `.appx` is attached to the latest GitHub release with the certificate and VCLibs dependency. For a new build, use Unity’s **Universal Windows Platform** target, x64 architecture, D3D, and IL2CPP; build the generated `.sln` in Visual Studio 2019 as **Release | x64** with the UWP C++ workload and v142 toolset.

**Fast graphics are recommended for Xbox Dev Mode.** In Karlson’s options, set graphics to **Fast** for the recommended console setting.

Install steps and required files are in [`XboxPort/README.md`](XboxPort/README.md). The package is for Developer Mode sideloading only; it is not an Xbox Store release and has not been tested or certified on Xbox hardware.

## Publish on GitHub Pages

The site entry point is the root `index.html`. In the repository settings, choose **Pages → Deploy from a branch → main → /(root)**. The `Build/` and `TemplateData/` paths remain relative so it works under the repository subpath.

## Attribution and limitations

Original Karlson content belongs to Dani. This is a fan port for non-commercial preservation and learning. Recovered and reconstructed components are described in the Unity project and release notes. The Xbox build requires a trusted self-signed certificate, its VCLibs dependency, and Xbox Developer Mode; it is not a retail console package.
