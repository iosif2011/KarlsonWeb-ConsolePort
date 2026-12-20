# Karlson Web Port

An unofficial browser port of Karlson.

Karlson and its original game assets belong to Dani. This project is shared for preservation and learning. I have no intention of making money from it. All rights to the original game remain with their respective owners.

## Play locally

Serve this folder with a static HTTP server. For example, with Python installed, run `python -m http.server 8000` from this folder, then open `http://localhost:8000/`.

## GitHub Pages

1. Put the contents of this folder at the root of your repository.
2. Open **Settings → Pages** in the repository.
3. Under **Build and deployment**, choose **Deploy from a branch**.
4. Select `main` and `/(root)`, then save.
5. Open the URL shown by GitHub once deployment finishes.

The site uses relative paths and uncompressed WebGL files for static hosting under a repository subpath. The `.nojekyll` file keeps GitHub Pages from processing the build as a Jekyll site.
