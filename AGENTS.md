# Deadfire restoration
- Keep the 1.9 sources at the repository root and the supplied sibling Mods Originais directory intact. Build 2.0 from the supplied NEW snapshot with Python in tools/. Treat OG as a reference only. Emit strict JSON and XML into build/, then package runtime files only.
- Use a dedicated restoration branch. Do not publish or merge without the maintainer's approval.
- Inspect the installed Assembly-CSharp and exported GameData read-only. Never commit or distribute game binaries, decompiled source, local saves or proprietary reference dumps.
- Keep GUID migrations explicit. Preserve progression conditions, training costs and valid class redesigns. Validate against all installed official exports. Separate static checks from in-game evidence.
- Run python tools/build.py, python tools/validate.py and the release packaging step from this folder. See the restoration report for prerequisites and test boundaries.
