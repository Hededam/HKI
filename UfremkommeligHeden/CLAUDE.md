# UfremkommeligHeden (HKI)

Unity VR-projekt. `companyName: HKI`, `productName: Herligheden`,
Android-pakkenavn `HKI.Sandheden`. De tre navne er historiske lag — lad dem
ligge medmindre der er en grund.

**Unity 6000.3.11f1** (Unity 6.3), installeret i `C:/Program Files/Unity/Hub/Editor/`.

## Arkitektur

To scener kører samtidigt, additivt:

- **`Assets/Scenes/TheBackgroundScene.unity`** er den persistente scene. Den
  holder player, inventory og det der skal leve på tværs. Lille (45 KB).
- De øvrige scener (`TutorialScenen`, `Akselsverden`, `LowPolyLand`,
  `EdderkoppeLand`, `Himlen`, `JumpingScene`, `Swarm`, `SwarmRuntime`,
  `OliverB`, `RollMyBall`) loades og unloades løbende, mens spilleren
  bevæger sig rundt. Alle 11 ligger i Build Settings — det skal de blive,
  ellers fejler additive loads i et build.

Konsekvens: **antag aldrig at en scene kører alene.** Et script der leder
efter player i sin egen scene er forkert; den ligger i baggrundsscenen.

## Frameworks

Projektet har tre VR-interaktionsstakke liggende. Status:

| Stak | Rolle |
|---|---|
| **BNG Framework** (VR Interaction Framework) | **Kanonisk.** Scener og prefabs hænger på den (`BNG_Gun_Pistol_Slide_Yellow`, `Breakable (skydHede)`, egne asmdefs `BNGHandPoser`, `BNGHandPoseID`) |
| XR Interaction Toolkit 3.3.1 | Installeret, `Assets/XRI/Settings` findes. Omfang ikke kortlagt |
| VRTK / Tilia | Kun `tilia.visuals.vignette`. Formentlig dødvægt |

**Vigtigt:** ingen af de 84 scripts i `Assets/Scripts` bruger `BNG`-,
`XR.Interaction.Toolkit`- eller `Tilia`-namespaces. Gameplay-koden er
framework-agnostisk. En frameworkudskiftning rammer altså prefabs og
scener — ikke C#-koden.

## XR-opsætning

Migreret til **OpenXR** 24. nov 2026. Tidligere kørte både
Standalone og Android på Oculus-loaderen, mens OpenXR-pakken lå installeret
men ubrugt — en halvfærdig migrering.

Nuværende tilstand:

- Begge platforme bruger **OpenXR-loaderen** (`Assets/XR/XRGeneralSettings.asset`,
  GUID `75defd74…`). `Initialize XR on Startup` er slået til for begge.
- Aktive controller-profiler: Oculus Touch (Quest 2), Meta Quest Touch Plus
  (Quest 3) og Touch Pro på Standalone; Oculus Touch, Touch Plus og Touch Pro
  på Android, plus `MetaQuestFeature`.
- `m_renderMode: 1` — Single Pass Instanced på PC, Multiview på Quest.
  Oculus-indstillingerne kørte Multi Pass; skiftet gav den ydelse gratis.
- `OculusQuestFeature Android` er bevidst slukket; afløst af `MetaQuestFeature`.

**Hvorfor profilerne måtte med i samme ombæring:** Oculus-loaderen havde sit
eget input og var uafhængig af OpenXR-profiler. OpenXR er det ikke — uden en
matchende profil melder controllerne sig slet ikke ind.

`com.unity.xr.oculus` 4.5.2 er stadig installeret men ubrugt. Kan fjernes, men
det har ikke hastværk, og `Unity.XR.Oculus.Settings` i
`EditorBuildSettings.asset` hører til den.

Build-mål: Quest 3 (primært) og Quest 2, ARM64, IL2CPP, `minSdk 24`,
`targetSdk 0` (= højeste installerede).

**Til PC VR:** Meta Quest Link-appen skal være aktiv OpenXR-runtime på Windows
(Link-appen → Indstillinger → Generelt → OpenXR Runtime). Har SteamVR taget
pladsen, kommer headsettet ind gennem SteamVR, og enhedsnavnene i
`.ai/xr-runtime.txt` ser anderledes ud.


### Crest-fælden (løst 8. dec 2026)

Crest ocean-pakken leverer sin **egen** `Assets/crest/Assets/XR/`-mappe med sit
eget `XRGeneralSettings` (guid `5fe11849…`). Den var registreret som projektets
aktive XR-indstillinger på to steder, så projektets eget
`Assets/XR/XRGeneralSettings.asset` (guid `ff6f3e5e…`) blev ignoreret:

- `ProjectSettings/EditorBuildSettings.asset` →
  `m_configObjects["com.unity.xr.management.loader_settings"]`
- `ProjectSettings/ProjectSettings.asset` → `preloadedAssets`

Crests udgave har `Standalone` med `m_InitManagerOnStart: 0` og `m_Loaders: []`,
og `Android` på Oculus-loaderen. Symptomerne var: intet headset i editoren
(`activeLoader: INGEN`), og `OculusBuildHooks.OnPreprocessBuild` der krævede
API 29 ved Android-build — en hook der slet ikke burde køre i et OpenXR-projekt.

**Hvis XR en dag holder op med at virke igen, så tjek de to pegepinde først.**
Begge skal pege på `ff6f3e5e…`:

```bash
grep -A1 loader_settings ProjectSettings/EditorBuildSettings.asset
grep -n "guid: ff6f3e5ef699e274ca62916806a610c6" ProjectSettings/ProjectSettings.asset
```

Crests filer er med vilje urørte — de ligger uden for git og kan ikke rulles
tilbage. Det er pegepindene der rettes, ikke pakken.

## Git

Repoet sporer **kun håndskrevet indhold** — ~1250 filer, 80 MB. De store
Asset Store-mapper (Models, Procedural Worlds, InfinityPBR, BNG Framework,
Blaze AI, crest, MapMagic, AZURE Nature, Audio, Textures) er ~6,3 GB og
ligger uden for git; de kan hentes igen fra Asset Store. Se `.gitignore`.

Et friskt clone er derfor **ikke** et kørende projekt. Repoet er et
sikkerhedsnet og en diff-historik, ikke en komplet backup.

## AI-broen

En AI-assistent kan læse og skrive filerne i denne mappe, men **kan ikke
starte Unity** — den kører i en isoleret Linux-VM uden adgang til Windows.
`Assets/Editor/AI/` lukker hullet ved at skrive Unitys tilstand ud i `.ai/`
(uden for `Assets`, så asset-databasen ikke reagerer på det):

| Fil | Indhold |
|---|---|
| `.ai/status.txt` | Unity-version, build target, play mode, åbne scener |
| `.ai/compile.log` | Compile-fejl og advarsler pr. assembly, nulstilles ved hver compile |
| `.ai/console.log` | Errors, exceptions og asserts med stacktrace. Nulstilles når Play starter |
| `.ai/xr-runtime.txt` | Hvilken loader der **faktisk** startede, og hvilke XR-enheder der melder sig ind. Skrives automatisk ~2 sek. efter Play |
| `.ai/scene-<navn>.txt` | Scenehierarki med komponenter. **Markerer manglende scripts.** Skrives automatisk når du gemmer en scene |

| `.ai/audit-missing-scripts.txt` | Alle brudte script-referencer i **alle** scener og prefabs, med objektnavn. Køres manuelt |
| `.ai/audit-unused.txt` | Hvad i `Assets` ingen build-scene afhænger af, opgjort pr. mappe i MB. Køres manuelt |
| `.ai/object-<navn>.txt` | Ét objekt med fuldt hierarki **og Inspector-værdier**. Køres manuelt på det valgte objekt |

Menu i Unity: **Tools → AI →** status, XR-rapport, dump åbne scener,
dump valgte objekt (med værdier), og **Audit →** manglende scripts /
ubrugte assets / begge.

### Om de to audits

`Manglende scripts` læser scene- og prefab-YAML som tekst i stedet for at
åbne scenerne — hurtigere, og det rører ikke den scene du har åben. En
komponent regnes som brudt hvis dens `m_Script`-GUID ikke kan slås op i
AssetDatabase. Det er det klassiske brud efter en pakkeopgradering:
objektet ligger der, men gør ingenting.

`Ubrugte assets` følger afhængigheder fra de scener der står i Build
Settings. Alt under `Resources/` og `StreamingAssets/` er udeladt, fordi
det loades ved navn og derfor ikke kan spores statisk. Listen er en
**pejling, ikke en sletteliste**.

### Arbejdsgang

1. AI retter filer direkte i mappen.
2. Du giver Unity fokus — den recompilerer af sig selv.
3. AI læser `.ai/compile.log`, retter videre.
4. Du trykker Play (med headset, hvis det er XR det handler om).
5. AI læser `.ai/console.log` og `.ai/xr-runtime.txt`.

> **Unity skriver ikke Project Settings til disk med det samme.** Ændringer i
> Project Settings (inkl. "Fix"-knapperne i Project Validation) ligger i
> hukommelsen indtil **File → Save Project** eller editoren lukkes. `Ctrl+S`
> gemmer kun scenen. Uden det kan en AI-assistent ikke se dine ændringer.

> **Det aktive build target styrer hvilke XR-indstillinger editoren bruger.**
> Play-in-editor med Quest Link kræver at build target er **Windows**. Står det
> på Android, bruger editoren Android-grænen af XR-opsætningen, og Link-testen
> fejler af en uinteressant grund.

### Regler for AI i dette projekt

- **Rør ikke** Asset Store-mapperne. De er uden for git; en fejl der er ikke
  til at rulle tilbage.
- Rediger scene- og prefab-YAML med stor varsomhed og kun med rent
  arbejdstræ, så det kan rulles tilbage. Foretræk et editor-script der
  laver ændringen.
- Scener er op til 14 MB. Læs `.ai/scene-<navn>.txt` i stedet for YAML.
- Commit før hvert større indgreb.

## Åbne beslutninger

### Built-in → URP

Projektet kører på **Built-in Render Pipeline**, ikke URP, selvom URP 17.3 er
installeret med global settings og en volume profile. Intet pipeline-asset er
tildelt: `m_CustomRenderPipeline` i GraphicsSettings er tom, og
`customRenderPipeline` er tom på begge kvalitetsniveauer (`PCVR` og `Quest`).
En URP-migrering er påbegyndt engang og aldrig gjort færdig.

De eneste URP pipeline-assets i projektet er tre stykker i
`Assets/Procedural Worlds/Gaia/Lighting/Content Resources/Universal Pipeline/`
til URP 7.2, 8.2 og 10.0. De er ikke tildelt, de er forældede, og de ligger
uden for git. **Tryk aldrig "Fix" på URP-regler i Project Validation** — den
vil redigere en af dem, og det kan ikke rulles tilbage.

Besluttet 8. dec 2026 at lade det ligge til VR kører. Et pipeline-skifte med
Gaia, Crest, MapMagic og InfinityPBR i projektet er et selvstændigt stykke
arbejde med materialekonvertering. Bemærk at Built-in er markeret deprecated
fra Unity 6.5; projektet er på 6.3, så der er ingen hast.
