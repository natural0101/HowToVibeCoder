# Source Sans 3 and Podkova sources

Gameplay uses unmodified official Adobe static SourceSans3-Regular.ttf (400) and SourceSans3-Semibold.ttf (600); note lowercase b. World lettering uses Podkova-SemiBold.ttf (600) and Podkova-ExtraBold.ttf (800), fully instantiated from the pinned Google Fonts variable source using fontTools 4.62.1. Menu Bitter fonts are separate.

`sources.json` pins official source URLs, byte lengths and SHA256 hashes. Source Sans remains unmodified because its license reserves the font name Source. Both families use SIL OFL 1.1; complete licenses are preserved here, in Assets/Fonts and in StreamingAssets/ThirdPartyFonts for distribution.

Run `python build_fonts.py --output <staging-directory> --repo <Unity-repository>` to reproduce and verify. The script runs with two CPU cores and a 120-second watchdog. It never writes Assets, registry or scenes and never launches Unity.

`verification_20261204.json` lists actual internal family/PostScript names, weights, output hashes and coverage. Source Sans covers the current RU/EN table. Podkova covers Russian including Yo/yo, English and digits, but DOES NOT contain U+2191/U+2192/U+2197 arrows. Render directional pictograms separately with a verified font or icon, never replace them with missing boxes. Chinese remains a separately selected CJK font.

These are installed font bytes and offline checks, not Unity or standalone visual acceptance.
