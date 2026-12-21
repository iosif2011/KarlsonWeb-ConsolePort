# Karlson Web and Controller Port

An unofficial browser port of Karlson.

Karlson and its original game assets belong to Dani. This project is shared for preservation and learning. I have no intention of making money from it. All rights to the original game remain with their respective owners.

## Play locally

Serve this folder with a static HTTP server. For example, with Python installed, run `python -m http.server 8000` from this folder, then open `http://localhost:8000/`.

https://iosif2011.github.io/KarlsonWeb-ConsolePort/

## Controls

The browser build supports keyboard and mouse controls and controller input. The controller overlay switches between keyboard and controller hints as you use each device. Xbox controller labels use A/B/X/Y and PlayStation controller labels use Cross/Circle/Square/Triangle.

| Action | Xbox controller | PlayStation controller |
| --- | --- | --- |
| Move | Left stick or D-pad | Left stick or D-pad |
| Camera | Right stick | Right stick |
| Jump | A | Cross |
| Crouch | B | Circle |
| Interact | X | Square |
| Drop | Y | Triangle |
| Fire | RB or RT | R1 or R2 |
| Pause | Start | Options |

Menu navigation uses the D-pad or left stick. A/Cross selects and adjusts a focused slider. B/Circle releases a slider or backs out. Controller mappings depend on the browser and operating system's gamepad mapping. Test the target controller in the browser.

This project includes Xbox controller support in the browser. It is not an Xbox console package. An Xbox Dev Mode app requires a separate UWP build using the licensed Xbox development tools.

