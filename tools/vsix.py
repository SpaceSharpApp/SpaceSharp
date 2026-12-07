"""Packs the VS Code extension in vscode/ into vscode/spacesharp.vsix.

A .vsix is a zip with a manifest: [Content_Types].xml, extension.vsixmanifest, and the extension's
own files under extension/. This writes that by hand, so packaging needs Python 3 and nothing else.
Run it from anywhere:  python tools/vsix.py
"""
import json
import zipfile
from pathlib import Path
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parent.parent / "vscode"
OUT = ROOT / "spacesharp.vsix"
# The extension's files, as (name in the folder, name inside the package).
FILES = [
    ("package.json", "extension/package.json"),
    ("extension.js", "extension/extension.js"),
    ("scanfile.js", "extension/scanfile.js"),
    ("notes.js", "extension/notes.js"),
    ("viewer.js", "extension/viewer.js"),
    ("viewer.css", "extension/viewer.css"),
    ("README.md", "extension/README.md"),
    ("LICENSE", "extension/LICENSE.txt"),
    ("icon.png", "extension/icon.png"),
]
CONTENT_TYPES = """<?xml version="1.0" encoding="utf-8"?>
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
<Default Extension=".json" ContentType="application/json"/>
<Default Extension=".js" ContentType="application/javascript"/>
<Default Extension=".css" ContentType="text/css"/>
<Default Extension=".md" ContentType="text/markdown"/>
<Default Extension=".txt" ContentType="text/plain"/>
<Default Extension=".png" ContentType="image/png"/>
<Default Extension=".vsixmanifest" ContentType="text/xml"/>
</Types>
"""


def manifest(package: dict) -> str:
    """The package manifest VS Code reads before it unpacks anything."""
    engine = package["engines"]["vscode"]
    tags = ",".join(package.get("keywords", []))
    return f"""<?xml version="1.0" encoding="utf-8"?>
<PackageManifest Version="2.0.0" xmlns="http://schemas.microsoft.com/developer/vsx-schema/2011" xmlns:d="http://schemas.microsoft.com/developer/vsx-schema-design/2011">
<Metadata>
<Identity Language="en-US" Id="{escape(package["name"])}" Version="{escape(package["version"])}" Publisher="{escape(package["publisher"])}"/>
<DisplayName>{escape(package["displayName"])}</DisplayName>
<Description xml:space="preserve">{escape(package["description"])}</Description>
<Tags>{escape(tags)}</Tags>
<Categories>{escape(",".join(package.get("categories", [])))}</Categories>
<GalleryFlags>Public</GalleryFlags>
<Properties>
<Property Id="Microsoft.VisualStudio.Code.Engine" Value="{escape(engine)}"/>
<Property Id="Microsoft.VisualStudio.Code.ExtensionDependencies" Value=""/>
<Property Id="Microsoft.VisualStudio.Code.ExtensionPack" Value=""/>
<Property Id="Microsoft.VisualStudio.Code.ExtensionKind" Value="{escape(",".join(package.get("extensionKind", ["ui"])))}"/>
<Property Id="Microsoft.VisualStudio.Code.LocalizedLanguages" Value=""/>
<Property Id="Microsoft.VisualStudio.Services.Links.Source" Value="{escape(package["repository"]["url"])}"/>
<Property Id="Microsoft.VisualStudio.Services.Links.Getstarted" Value="{escape(package["repository"]["url"])}"/>
<Property Id="Microsoft.VisualStudio.Services.Links.Learn" Value="{escape(package["homepage"])}"/>
<Property Id="Microsoft.VisualStudio.Services.GitHubFlavoredMarkdown" Value="true"/>
<Property Id="Microsoft.VisualStudio.Services.Content.Pricing" Value="Free"/>
</Properties>
<License>extension/LICENSE.txt</License>
<Icon>extension/icon.png</Icon>
</Metadata>
<Installation>
<InstallationTarget Id="Microsoft.VisualStudio.Code"/>
</Installation>
<Dependencies/>
<Assets>
<Asset Type="Microsoft.VisualStudio.Code.Manifest" Path="extension/package.json" Addressable="true"/>
<Asset Type="Microsoft.VisualStudio.Services.Content.Details" Path="extension/README.md" Addressable="true"/>
<Asset Type="Microsoft.VisualStudio.Services.Content.License" Path="extension/LICENSE.txt" Addressable="true"/>
<Asset Type="Microsoft.VisualStudio.Services.Icons.Default" Path="extension/icon.png" Addressable="true"/>
</Assets>
</PackageManifest>
"""


def main() -> None:
    package = json.loads((ROOT / "package.json").read_text(encoding="utf-8"))
    # A fixed date on every entry, so the same sources always give the same bytes and the file only changes in git when they do.
    stamp = (2026, 1, 1, 0, 0, 0)
    with zipfile.ZipFile(OUT, "w", zipfile.ZIP_DEFLATED) as package_zip:
        entries = [("extension.vsixmanifest", manifest(package).encode("utf-8")), ("[Content_Types].xml", CONTENT_TYPES.encode("utf-8"))]
        entries += [(inside, (ROOT / name).read_bytes()) for name, inside in FILES]
        for inside, data in entries:
            package_zip.writestr(zipfile.ZipInfo(inside, stamp), data, zipfile.ZIP_DEFLATED)
    print(f"{OUT.name}: {OUT.stat().st_size} bytes, version {package['version']}")


if __name__ == "__main__":
    main()
