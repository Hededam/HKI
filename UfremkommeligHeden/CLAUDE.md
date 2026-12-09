# UfremkommeligHeden (HKI)

Unity VR-projekt. `companyName: HKI`, `productName: Herligheden`,
Android-pakkenavn `HKI.Sandheden`. De tre navne er historiske lag — lad dem
ligge medmindre der er en grund.

**Unity 6000.3.11f1** (Unity 6.3), installeret i `C:/Program Files/Unity/Hub/Editor/`.

## Hvad projektet er

Mads underviste i 3D og gamedesign. UfremkommeligHeden er halvt hans eget
legeprojekt og halvt **et sted hvor eleverne kunne vise de 3D-assets de
lavede** — en udstillingsverden i VR, ikke et spil der skal udgives.

`TutorialScenen` er centralen. Derfra rejser man til de andre verdener via
klipbordet i venstre hånd. På armbåndet har man **Tid** og **XP**, som man
får mere af ved at gøre ting; løber Tid eller Live ud, havner man i `Himlen`
og skriver sit navn på et scorebord.

| Scene | Hvad den er |
|---|---|
| `TutorialScenen` | Centralen, og udstilling af elevassets |
| `LowPolyLand`, `OliverB` | Steder hvor elevernes assets lå |
| `Akselsverden` | Jetpack-flyvespil på en ø bygget med Gaia |
| `JumpingScene` | Parkourbane lavet af en elev |
| `Swarm` | Forsøg på en wave shooter |
| `RollMyBall` | Spilleren bliver en kugle der ruller ned ad en rampe og samler point |
| `EdderkoppeLand` | Arbejde med fobier, justerbart antal edderkopper |
| `Himlen` | Scorebord når Tid eller Live rammer nul |

**Konsekvens for al rådgivning:** scenerne er *bevidst* forskellige i stil,
fordi de rummer forskellige elevers arbejde. Et forslag om at ensrette
kunststilen arbejder imod projektets formål. Det samme gælder forslag om at
skære scener væk — flere af dem er elevarbejde.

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

### Player-rigs

Der findes **to** rigs i brug, og en håndfuld gamle:

| Rig | Hvor | Rolle |
|---|---|---|
| `Assets/Prefabs/PlayerRIG.prefab` | instantieret i `TheBackgroundScene` | Hovedrigget |
| rig bygget direkte i `Assets/Scenes/Himlen.unity` | kun den scene | Bevidst begrænset — se nedenfor |

`XR Rig Rigidbody.prefab`, `… 1`, `… -op`, `… - old` og
`… -DenJegBruger` er **gamle**. Ingen af dem bruges i nogen scene — heller
ikke den der hedder `DenJegBruger`, trods navnet.

**Himlen er ikke en almindelig bane.** Man kommer dertil når spillerens
**Life** eller **Time** rammer nul, og dér skriver man sit navn på et
scorebord. Rigget er med vilje begrænset: `JumpInput` og `SprintInput` står
på `None`, og det skal de blive. **Kør ikke `Tools → AI → Opsætning` i den
scene** — den ville give hop og løb til et rig der ikke skal have det.
Rigget viser heller ingen hænder, så dets `DebugMenu` er usynligt uanset om
det står aktivt. Det skal altså ikke "rettes".

Spillerens status vises på et armbånd på venstre håndled,
`LeftController/Data bracelet/bracelet.001`, med `FPSText`, `TimeText`,
`XpText` og `LifeText` — altså Tid, XP og Live.

**Fælde:** `PlayerRIG` er en *prefab-instans* i `TheBackgroundScene`. En
instans gemmer ikke sit navn som `m_Name` i scenens YAML, så et grep efter
`m_Name: PlayerRIG` finder ingenting, og scenen ser ud til kun at have syv
objekter. Søg efter prefab'ens GUID `1b4e8d42157e67945a94f0149eb3084d` i
stedet. Scenen har 84 overrides på instansen, heraf fem `m_IsActive`.

Begge rigs bruger BNG's `SmoothLocomotion`. Hop og løb læses derfra: den
tjekker først listen `JumpInput`/`SprintInput` af `ControllerBinding` og
falder derefter tilbage på `JumpAction`/`SprintAction` fra
`VRIF Default Input Actions`. Listen vinder, så den er det enkle sted at
binde knapper.

`Tools → AI → Opsætning` sætter hop på B og løb på A, og kobler klipbordet
(`DebugMenu`) til menu-knappen via BNG's `ToggleActiveOnInputAction`.
Punkt 1–3 arbejder på prefab'en, punkt 4 på den åbne scene — brug punkt 4
til Himlen.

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

### Kontrolnavne skiftede med OpenXR

Det gamle Oculus XR-plugin og OpenXR navngiver controller-knapperne
forskelligt. Bindings skrevet mod Oculus-layoutet holder op med at virke
efter migreringen, **uden fejl i konsollen** — actionen fyrer bare aldrig.

Fundet 9. dec 2026: `XR LeftHand/Menu` i `VRIF Default Input Actions` var
bundet til `<XRController>{LeftHand}/start`. OpenXR's Touch-profil
(`OculusTouchControllerProfile.cs` i pakken) udstiller knappen som
**`menu`**. Der er nu bindings til begge, så den virker uanset loader.

Mistænker du en død knap: slå kontrolnavnene op i
`Library/PackageCache/com.unity.xr.openxr@*/Runtime/Features/Interactions/`.
Profilen lister sine controls med `name = "..."`.

Knapperne læses to steder uafhængigt af hinanden: BNG's egne
`ControllerBinding`-lister (`JumpInput`, `SprintInput`) går gennem
`InputBridge` og er **upåvirkede** af dette, mens `InputActionReference`-felter
går gennem bindings og er sårbare. Derfor virkede hop og løb med det samme,
mens klipbordet ikke gjorde.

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

## Scener på pause, og hvad der er dødt

Flere scener er **bevidst lukket af**, så man ikke havner i dem ved et uheld.
De tilsvarende knapper på klipbordet (`DebugMenu`) er slået inaktive —
`Button (EdderkoppeLand)`, `Button (Swarm)`, `Button (Matmatik)`. En grå knap
dér betyder altså "sat på pause", ikke "i stykker".

**EdderkoppeLand bygges om forfra.** Besluttet 9. dec 2026 efter et forsøg
på at lappe den. Hvad vi nåede at finde ud af, så næste forsøg ikke starter
forfra:

- NavMesh'en er **i orden**: fladen er bagt (`NavMesh-Navigation.asset`,
  3,4 MB), Terrain har en NavMeshModifier og er med i baken, og alle 26
  agenter har samme agent-type som fladen (0, Humanoid). `m_CollectObjects`
  står på "Marked With Modifier", så kun objekter med en NavMeshModifier
  kommer med — det er de 215 i scenen.
- Der var **ingen scripts i scenen**. En NavMeshAgent uden destination står
  stille; det var derfor de ikke bevægede sig.
- **Ingen af de 26 edderkopper har en Animator.** De ni i scenen hører til
  spillerens hænder (BNG). Derfor gled de hen over jorden.
- Da de fik Animator og `Spider 1.controller` på, gik de **sidelæns med fuld
  fart**. Modellens fremad-akse flugter ikke med agentens bevægelsesretning —
  et spørgsmål om FBX-import, rotation og avatar, ikke om navigation.

`Assets/Scripts/EdderkoppeWander.cs` og `EdderkoppeAnimation.cs` ligger klar
og er uafhængige af scenen. `Tools → AI → Opsætning → 5` og `6` sætter dem på
alle NavMeshAgents i den åbne scene.

**EdderkoppeLand** er et projekt på pause som skal tages op igen. Scenen er
til at arbejde med fobier: man kan skrue op for hvor mange edderkopper der
kravler rundt. Den har ét brudt script, tilføjet på en instans af
`Assets/Models/Hede-modeller/Ramme3-3.fbx`. Guid'et `43f86b14…` findes
**ikke** i git-historikken, så komponenten skal skrives om fra bunden — den
kan ikke hentes frem. Scenen er i Build Settings.

**Dødt med vilje — gendan ikke:**

- **Pac-Man** (`Ghost_Base`, `Pellet`, `Power_Pellet`). En elevs 2D-spil som
  aldrig lykkedes at portere ind. Alle otte scripts (`Ghost`, `GhostChase`,
  `GhostScatter`, `GhostFrightened`, `GhostHome`, `GhostEyes`, `Pellet`,
  `PowerPellet`) ligger i historikken, og der har ligget et separat
  `Pacman Project/` i repoet. Besluttet 9. dec 2026 at lade det ligge.
- **Computerpulten** (`CumputerPult3.prefab`). Den gamle måde at skifte scene
  på: gå hen til pulten, vælg scene, tryk. Opgivet fordi man ikke kunne tage
  objekter med sig, og scripts skulle skrives om ved hver ændring.
  Klipbordet i venstre hånd er efterfølgeren. Dens brudte reference peger på
  `a0baab2f…`, som engang var `MainMusicHede.cs`; den fil findes stadig, men
  har i dag guid `444cafa8…`. **Et guid kan skifte** hvis en fil flyttes
  eller får sin `.meta` genskabt uden for Unity — og så brækker alle
  referencer til den lydløst.

De tre brud i `school/DemoScene` (`PP`, `Camera`) kommer fra en fjernet
pakke, formentlig Post Processing v2, og findes ikke i historikken.

## Galleriet

Elevernes modeller ligger i `Assets/Models`, 161 stk., mange i undermapper
opkaldt efter eleven. Omkring 40 procent bliver ikke brugt af nogen scene —
ikke fordi de er dårlige, men fordi det koster en aften at stille hver enkelt
op i hånden. `Assets/Editor/Galleri/GalleriBygger.cs` gør det til ét klik.

**Byg udstilling af valgt mappe** — vælg en mappe i Project-vinduet. Pr. model
laves en sokkel (Cube, 0,8 × 0,9 × 0,8), modellen instantieres, skaleres så
største mål bliver 1 m, og sættes oven på soklen ud fra sine renderer-bounds.
Nameplate via TextMeshPro. 6 pr. række, 2 m mellemrum. Alt kan fortrydes med
Ctrl+Z.

**Gør valgt udstilling gribbar** — eftermontering på en udstilling der allerede
står og måske er flyttet på plads i hånden. Vælg udstillingens rod-objekt.
Parrer `Sokkel - <navn>` med `<navn>` og springer modeller over der allerede
har en Grabbable.

### Grib og sæt tilbage

Samme mekanik som spillerens inventory-bælte, altså BNG:

- **Modellen** får BoxCollider (fra de beregnede bounds, omregnet til
  lokalrum), Rigidbody og `BNG.Grabbable`.
- **Soklen** får et søskende-objekt `Snap` med trigger-BoxCollider,
  `BNG.GrabbablesInTrigger` og `BNG.SnapZone`. `StartingItem` peger på
  modellens Grabbable.
- `ScaleItem = 1` er vigtigt. SnapZone skalerer det holdte objekt til
  `OriginalScale * ScaleItem`, og `OriginalScale` læses fra transformen ved
  opstart — derfor overlever vores normalisering kun med 1. En enkelt model
  kan få en anden størrelse i zonen med en `SnapZoneScale`-komponent.
- `SnapZone` har **ingen** `[RequireComponent]` på `GrabbablesInTrigger`, men
  `Start()` henter den med `GetComponent`. Den skal sættes på eksplicit, ellers
  virker zonen ikke.
- `CanSwapItem` er sand, så enhver model kan stilles på enhver sokkel. Det er
  med vilje — eleverne skal kunne bytte om.

`Assets/Scripts/GalleriGenstand.cs` er sikkerhedslinen. I et rum med elever
bliver ting tabt. Falder en model gennem gulvet eller triller den væk, kan den
ikke sættes tilbage, og soklen står tom resten af timen. Scriptet henter den
hjem — ind i sin egen SnapZone hvis den er fri, ellers til stedet den stod.
Det gør intet, så længe modellen holdes eller står i en zone.
`HentHjemEfterSekunder` er 0 (slået fra) som standard; sæt den hvis modeller
skal samle sig selv op fra gulvet.

Editor-scripts i dette projekt bruger `FindType(...)` + `SerializedObject` i
stedet for direkte referencer til BNG. Det betyder at værktøjet ikke kan
brække kompileringen hvis en pakke mangler eller flytter sig.

## Åbne beslutninger

### A* Pathfinding Project Pro

Mads **ejer** den, men den er ikke hentet ned (udgiver: Aron Granberg; ikke i
Asset Store-cachen på hjemmemaskinen pr. 9. dec 2026). Kandidat til
EdderkoppeLand hvis antallet af edderkopper skal skrues markant op — A\*
håndterer mange agenter og indbyrdes undvigelse bedre end Unitys NavMesh.
Med de nuværende 26 agenter er der ingen grund til at skifte.

### Næste skridt: gennemgang af assets

Aftalt 9. dec 2026: når katalogisering og oprydning er færdig, sender Mads en
liste over sine assets, og vi brainstormer hvad der skal bygges videre på.
Audit-rapporterne i `.ai/` er et godt udgangspunkt — særligt
`audit-unused.txt`, som viser at Blaze AI (281 MB) slet ikke er i brug.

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
