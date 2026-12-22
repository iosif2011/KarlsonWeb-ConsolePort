# Xbox Dev Mode port

This folder contains the public signing certificate and the x64 Visual C++ runtime dependency for the Xbox Dev Mode package. Download the signed game package from the [latest GitHub release](https://github.com/iosif2011/KarlsonWeb-ConsolePort/releases/latest).

## Install on Xbox Dev Mode

1. Start the Xbox in Developer Mode and open Device Portal from a computer on the same network.
2. Install `KarlsonFanPort.cer` as a trusted package certificate.
3. Install `Dependencies/x64/Microsoft.VCLibs.x64.14.00.appx` as the dependency.
4. Install `Karlson-Xbox-DevMode-x64.appx` from the latest release.
5. Launch Karlson from Dev Home.

Use **Fast** graphics in the game options for the recommended Xbox Dev Mode setting.

This is an unofficial x64 UWP Dev Mode build, not an Xbox Store release. It uses a self-signed certificate that must be trusted on the console. Xbox hardware testing and platform certification have not been completed.
