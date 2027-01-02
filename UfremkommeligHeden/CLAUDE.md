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
| `Swarm`, `SwarmRuntime` | Wave shooter: lobby med våben og indstillinger, og selve banen |
| `RollMyBall` | En kugle triller på en kæmpe drejende torus, samler mønter og undgår træer og huse |
| `EdderkoppeLand` | Arbejde med fobier, justerbart antal edderkopper |
| `TroldeStudiet` | Tv-studie, omdrejningspunkt for skoleårets elevprojekt: elevernes ting på hylder, der kan anmeldes |
| `TroldeHulen` | Hulen bag troldespejlet i `TroldeStudiet`: svampe, lysende å og podier til elevernes store ting |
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

**Play starter altid fra `TheBackgroundScene`** (`PlayFraStart.cs`, 1. jan 2027), uanset hvilken scene der er åben, og den
åbne scene kommer tilbage bagefter. Gælder scenerne i Build Settings undtagen `Himlen`, som har sin egen spiller. Slås til og
fra i **Tools → AI → Spiller**, pr. maskine.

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
på `None`, og det skal de blive. **Kør ikke `Tools → AI → Spiller` i den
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

`Tools → AI → Spiller` sætter hop på B og løb på A, og kobler klipbordet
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

Menu i Unity: **Tools → AI → Diagnostik →** status, XR-rapport, dump åbne scener,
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

**EdderkoppeLand er bygget om 26. dec 2026, se afsnittet nederst.** Det næste er historik.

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
og er uafhængige af scenen. `Tools → AI → Agenter` sætter dem på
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

**Udstillingsstykker bruger ALMINDELIG fysik. Gor dem ikke kinematiske.**
Rigidbody med tyngdekraft, ikke kinematisk, og Grabbable med BNG's
standardindstillinger. Samme som alt andet man baerer rundt paa i
TutorialScenen (`Box` bruger `GrabPhysics: 0`, de fleste andre `4`). Kun ting
der SIDDER i et hylster, som `GrabbableBallArm`, bruger `1` (`Kinematic`).

**Dette er en rettelse af min egen fejl, og den maa ikke gentages
(17. dec 2026).** Den 10. dec satte jeg `GrabPhysics: 1` for at undgaa en
formodet fysikeksplosion fra "407 MeshCollidere" paa maze.fbx. Praemissen var
forkert: de 407 er RENDERERE, og elevmodellerne har 0 collidere. Aendringen
loeste intet og skabte en ny fejl.

Med `Kinematic` og `ParentToHands: false` lerper
`Grabbable.UpdateKinematicPhysics` genstanden mod haanden hver frame i stedet
for at foraeldre den til den:

```
movePosition(Vector3.Lerp(transform.position, destination, fractionOfJourney));
moveRotation(Quaternion.Lerp(transform.rotation, destRotation, Time.deltaTime * 20));
```

Genstanden haler derfor efter haanden. Brugeren beskrev det som at sverdet og
guitaren "laggede rundt i luften" - det var aldrig framerate. Beviset kom da
han bemaerkede at hans EGEN haandplacerede guitar ikke gjorde det: samme
model, anden opsaetning.

**Ingen automatisk hjemsendelse.** `ReturnToSnapZone` blev fjernet 17. dec
paa brugerens oensker: man skal kunne tage tingene MED sig. Soklens SnapZone
staar stadig klar, saa man kan saette tingen tilbage bevidst.

**Frysningen er IKKE loest (10. dec 2026).** Udelukket med maalinger og
tests: trekantantal (inuk 3.620 virker, Patrik 56.237 froes), teksturer
(Oliver noha har nul teksturer og froes), Single Pass Instanced, graphics-API
(D3D11), OpenXR-runtime (Oculus 1.210.0), to rigs, Run In Background, og
**hele grib-opsaetningen** - Patrik froes ogsaa med grib slaaet fra, altsaa
uden Rigidbody, Grabbable, SnapZone og trigger. Ogsaa udelukket: collidere
(elevmodellerne har 0, maalt) og animationer (Oliver noha har nul AnimCurve,
AnimationStack og Deformer i FBX'erne, og fryser alligevel), og draw calls
(Oliver noha har 23 renderere i alt og fryser; Patrik har 419).

Det foerste reelle spor kom da brugeren bemaerkede at scenen KOERTE, og at
det var selve grebet der laggede. Se afsnittet om maalestok nedenfor. Tilbage staar soklerne,
model-instanserne, navneskiltene og renderingen. Naeste skridt: maal
Oliver noha (seks smaa props, nul teksturer, fryser) mod inuk (fem smaa
props, virker), og afproev i Game view uden headset for at se om det
overhovedet er VR-specifikt.

**Det ligner et stereo-problem og er det ikke.** Jeg brugte en halv formiddag
paa Single Pass Instanced, graphics-API og OpenXR-runtime, foer tallene viste
at det var fysikken. Maal altid med
`Tools -> AI -> Galleri -> Maal vaegten af det valgte` foerst: kig paa
**renderere og collidere**, ikke paa trekanter. inuk har 3.620 trekanter og
én renderer pr. model og virker; Patrik har 56.237 trekanter og 419 renderere
og froes. Trekantantallet sagde intet.

**To af seks modeller i Oliver noha braekker VR, og aarsagen er ikke fundet
(15. dec 2026).** Bisektion: Amogus alene virker; `Big ass sword` og
`Halloween!` braekker den hver for sig. Ingen fejl i konsollen ud over scenens
kendte BNG.Damageable-exceptions.

Udelukket ogsaa denne dag: trekantantal (Amogus har FLEST og virker),
oedelagte bounds (Halloween! har sunde bounds og fejler) og importskala
(Smoke grenat i inuk har en endnu mindre skalafaktor og virker).

Naeste skridt er Unitys Profiler, ikke flere hypoteser. Seks teorier faldt paa
maalinger i loebet af to dage; hver kostede en testrunde hos brugeren.
Spoergsmaalet der skal besvares foerst: er det CPU eller GPU, og hvilke tre
poster topper i Hierarchy.

**Oedelagte bounds skal afvises, ikke skaleres efter (15. dec 2026).**
`Big ass sword.fbx` har 21.110 trekanter i en kasse paa 0 x 0 x 0,01. En
kasse der er nul i to akser er en linje - meshets bounds passer ikke til dets
geometri. Normaliseringen saa `largest = 0,01` og blaeste modellen 100x op.
Bisektion paa Oliver noha pegede paa netop denne model: med den slaaet fra
koerte udstillingen.

Byggeren springer nu saadan en model over med begrundelse i `setup.log`, og
maaleren flagger den paa forhaand. Reglen: ÉN lille akse er fint (et skjold,
en plade), to eller tre er oedelagt. Vaerts-rettelsen nedenfor loeste det
ikke alene - den var inde da det stadig froes.

**Skaleringen maa ALDRIG ligge paa det objekt haanden haegter sig i.**
Elevmodellerne er bygget i vildt forskellige maalestokke: `Big ass sword`
maaler 0,01 enheder og skal 100x op, `obelisk` maaler 18 og skal ned, og
`black box` har bounds paa nul. Normaliserer man ved at skalere selve
modellens rod, foelger haandmodellen med op i 100x stoerrelse, fordi BNG's
`Grabbable` har `ParentHandModel = true` som standard. Symptomet er at
scenen koerer fint, men alt lagger voldsomt i det oejeblik man griber.

Derfor: hver genstand ligger i en VAERT med skala 1. Rigidbody, Grabbable,
collider og `ReturnToSnapZone` sidder paa vaerten, hvor én enhed er én meter.
Modellen er et barn der skaleres. Soklens zone ligger samme sted som vaerten,
saa genstanden snapper tilbage til noejagtigt sin egen plads. Saet ogsaa
`ParentHandModel: 0` paa vaertens Grabbable, ikke kun paa zonens.

**Zonens egen Grabbable har to ikke-indlysende indstillinger.** Begge er
afledt af `HolsterRight (1).prefab`, som virker:

- `GrabPhysics: 2` (`None`). Standarden er `Velocity`, som kraever en
  Rigidbody — og `Grabbable` leder baade paa sig selv OG paa foraelderen
  (`Grabbable.cs` 483-491). Har ingen af dem en, bliver `rigid` null, og
  `setupVelocityGrab` kaster paa `rigid.useGravity`. Udleveringen naas
  aldrig, og haanden saetter sig fast paa en sokkel der ikke kan flytte sig.
  Hylsteret slap kun for det, fordi det sidder under rigget, som HAR en
  Rigidbody.
- `ParentHandModel: 0`. Standarden er `true`, og saa foraeldres
  haandmodellen til soklen. Zonen slippes igen med
  `DropItem(..., resetParent: false)`, saa handsken bliver haengende i
  luften praecis hvor man greb.

**Editor-vaerktoejer skal bruge `Undo.AddComponent`, ikke `AddComponent`,**
og registrere nye objekter med `Undo.RegisterCreatedObjectUndo` STRAKS efter
`new GameObject`. Gjorde man det til sidst, kunne et Ctrl+Z efterlade et tomt
GameObject uden komponenter. Det stod i scenen som `Snap - pirate ship` uden
en eneste komponent, og snapzonerne virkede derfor ikke.

**Byg-loekker skal have try/catch pr. element.** En exception midt i loekken
afbroed hele koerslen, saa kun den foerste model blev placeret - og
`Report()` blev aldrig naaet, saa der var ingen log at finde aarsagen i.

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

### Faelder i vaerktoejerne (laert 10. dec 2026)

**Tidsstempler paa mounten lyver.** `stat` i containeren giver andre tider for
Unity-skrevne filer end Unity selv. Det fik mig til at tro at Unity ikke havde
kompileret, og give raad ud fra en 30 minutter gammel log. Laes altid tiden
*inde i* filen: `.ai/compile.log` starter med `HH:MM:SS compile startet`,
`.ai/status.txt` og `.ai/xr-runtime.txt` har deres egen foerste linje.
Unitys ur laa ca. 1 time foran containerens.

**Unity kompilerer ikke med det samme.** Der gik otte minutter fra en filaendring
til kompilering. Tjek loggens egen tid mod hvornaar aendringen blev skrevet,
foer en test tolkes som en fejl i koden.

**GUID-indekset skal daekke Packages.** Et indeks bygget af `Assets/` alene
meldte min helt nye `SnapZoneUdtag` som "manglende script". Et indeks er ogsaa
aldrig nyere end da det blev bygget - genbyg det efter nye filer.

**compile.log viser kun seneste kompilering.** `OnCompileStarted` afkorter
filen. Advarsler for filer der ikke blev kompileret igen, staar derfor ikke i
den.

## Menuen Tools → AI

Ryddet op 15. dec 2026. Foer laa diagnostikken loest i toppen og
opsaetningen hed "1" til "6", hvor tallene ikke sagde noget.

- **Galleri** — Byg udstilling af det valgte · Maal vaegten af det valgte ·
  Reparer grib paa valgt udstilling · Grib paa nye udstillinger (flueben) ·
  Bisektion → Halver det valgte / Slaa alle til igen
- **Spiller** — Hop paa B, loeb paa A · Klipbord til og fra med menu-knappen ·
  Begge dele paa én gang · Saet op i den aabne scene
- **Agenter** — Lad agenterne vandre · Giv agenterne animation
- **Audit** — Manglende scripts i hele projektet · Hvad bruges ikke? · Koer begge
- **Diagnostik** — Skriv status nu · Skriv XR-rapport nu · Dump aabne scener ·
  Dump valgte objekt (med vaerdier) · Aabn .ai-mappen

Baade byggeren og maaleren tager ENTEN markerede modeller (ctrl-klik) ELLER en
hel mappe.

## Beslutning: elevmodeller der ikke kan koere i VR (15. dec 2026)

Brugerens konklusion, og den staar: en del af de modeller tidligere elever
lavede er ikke gode nok til VR. Frysningen jages ikke laengere som en fejl i
galleriet. I stedet skal vaerktoejet flagge og springe over, og udstillingen
bygges af de modeller der virker.

Maalt i Oliver noha: Amogus virker; Big ass sword og Halloween! braekker
udstillingen hver for sig. Hele inuk-mappen virker.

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

### Built-in → URP (migreret 15. dec 2026)

Projektet kører nu **URP 17.3**. Rollback-punkt: Mads' fulde kopi af
projektmappen fra før migreringen (git dækker kun ~80 MB af ~6,4 GB).

Pipeline-assets ligger i `Assets/URPDefaultResources/`: `PCVR.asset` og
`Quest.asset` (ét pr. kvalitetsniveau) med `Default_Forward_Renderer`.
`Graphics → Default Render Pipeline` peger også på PCVR. **Det skal den** —
se MapMagic-fælden nedenfor.

Værktøjet er `Assets/Editor/AI/AiUrpMigrering.cs`, menuen `Tools → AI → URP`:
1 snapshot (kun på Built-in), 2 fjern Crest, 3 efterkontrol/reparation,
4 genimporter modeller med indlejrede materialer, 5 erstat Unitys indbyggede
materialer (`Default-Material` o.l.), 6 konverter resten (partikler, Standard,
Legacy), 7 ret terræn + tekstrapport, 8 Quest-tuning. Punkt 3 og 7 kan køres igen når som
helst; de skriver `.ai/urp-*.txt`. Snapshottet `.ai/urp-snapshot.tsv` er
kildedata fra Built-in — overskriv det aldrig.

**Hvad der blev gjort:**
- **Crest er fjernet helt** (mappen slettet). Akselsverdens hav er nu en
  simpel flade, `Hav (erstatter Crest)` ved y=-1 uden collider, materiale
  `Assets/Materials/Hav (erstatter Crest).mat`. `UnderwaterRenderer` er
  fjernet fra `CenterEyeAnchor`. Crest-fælden i XR-afsnittet kan dermed ikke
  opstå igen fra den kant.
- **AZURE Nature** er gen-importeret fra Asset Store (v1.2.0, URP-shaders).
- **Gaia PW_General** er sat på URP Lit i hånden (vind og cover-lag tabt).
- Unitys Render Pipeline Converter klarede kun 354 materialer. Partikler,
  Legacy og en del Standard blev ladt urørt og klaret af punkt 6.

**Fælder:**
- **Readonly Material Converter hænger** i dette projekt (vinduet nulstilles
  af URP's materialeopgradering midt i initialiseringen). Brug punkt 5.
- **Konverteren sætter URP pr. kvalitetsniveau og lader Graphics stå tom.**
  Tjek `GraphicsSettings.currentRenderPipeline`, ikke `defaultRenderPipeline`.
- **MapMagic-fælden:** MapMagic laver selv terrænmaterialet ud fra
  `GraphicsSettings.defaultRenderPipeline`. Står den tom, laver den
  `Nature/Terrain/Standard` — terrænet bliver *gennemsigtigt*, ikke pink.
  Materialet ligger indlejret i scenen, så ingen konverter ser det.
- **Al UI kun i venstre øje i Single Pass Instanced** (multi-pass virkede)
  var en forældet shader-cache efter pipeline-skiftet. Løsning: luk Unity,
  slet `Library/ShaderCache`, åbn igen. Prøv det før du jagter shaders.
- 109 modeller i build har **indlejrede FBX-materialer**. Konverteren rører
  dem ikke; de skal genimporteres efter URP er aktiv (punkt 4).
- **`.glb`-modeller (avatarerne)** importeres af glTFast, ikke `ModelImporter`,
  så punkt 4 sprang dem over, og de forblev pink. **Punkt 9** genimporterer
  alle modeller med pink indlejrede materialer; log i `.ai/urp-pink.txt`.
- Lyset er næsten kun realtime (Himlen har 2 bagte, JumpingScene 1 mixed),
  men Baked GI er slået til overalt, og **LowPolyLand har lightmaps** (himmel-
  lys bagt ind). Grep efter `m_Lightmapping` skal fjerne `\r` først —
  scenerne har CRLF, og et mønster med `$` finder ellers ingenting.
- **Generate Lighting sletter delt LightingData.** TutorialScenen hed engang
  "Start scenen"; dens LightingData lå i `Scenes/Start scenen/` og blev delt
  med OliverB, Himlen og RollMyBall. Generate Lighting i TutorialScenen lavede
  `Scenes/TutorialScenen/` og slettede den gamle, så de tre stod uden
  ambient lys (mørke). Ring world-mappens LightingData blev også slettet
  (ingen scene brugte den). Tjek `m_LightingDataAsset` før du genererer.
- **Ekstra lys pr. objekt:** Built-in tegnede lys ud over `pixelLightCount`
  pr. vertex; URP dropper dem. Scener med mange punktlys (LowPolyLand 35,
  TutorialScenen 19) bliver mørkere. PCVR bør have Per Object Limit 8.
- 11 materialer stod på `Hidden/InternalErrorShader` allerede før migreringen.

**Quest-tuning (punkt 8):** `Quest.asset` har HDR fra og MSAA 4x. Den delte
renderer har `Intermediate Texture: Auto` (konverteren satte *Always*, som er
en ekstra fuldskærmskopi pr. frame). PCVR står på HDR og MSAA 2x.

**Fælde:** editoren kørte på kvalitetsniveauet **Quest** selvom build target
var Windows, så Link-tests brugte Quest-assettet. Et PC-build bruger PCVR
(`m_PerPlatformDefaultQuality`). Punkt 8 sætter editoren efter build target;
tjek `m_CurrentQuality` i `QualitySettings.asset` hvis Link-test og build ser
forskellige ud.

**Status ved stop 15. dec 2026 kl. 15** (lyset var halvvejs):
1. Gendan i GitHub Desktop (Discard changes) de slettede filer i
   `Scenes/Start scenen/` og `Scenes/HKI Ludus Island (Ring world)/`.
2. Generate Lighting i Himlen, OliverB og RollMyBall — de peger stadig på
   den slettede `f1173115` (Start scenen) og er derfor mørke.
3. PCVR.asset → Lighting → Additional Lights → Per Object Limit fra 2 til 8.
4. Nogle scener blev *for lyse* efter Generate Lighting — ikke undersøgt
   endnu. Første mistanke: LowPolyLand, hvis lightmaps er bagt om under URP.
5. Derefter: visuel gennemgang af elevscenerne i headset, AZURE-vegetation
   i LowPolyLand (cutout, tosidede blade, vind), Quest-build med Multiview.

Bemærk: `Assets/crest` lå faktisk i git (ikke kun lokalt, som Git-afsnittet
siger). Sletningen står som ucommittet i GitHub Desktop.

## Desktop-tilstand (spil uden headset)

Begge rigs (`PlayerRIG.prefab` og riget i `Himlen.unity`) har **allerede**
BNG's `VREmulator`, konfigureret med `VRIF Emulator Actions`. Den slår kun
til når `InputBridge.HMDActive` er falsk, så med headset er intet ændret.
Med `EditorOnly = true` (standard) virker den kun i editoren: i et build
springer `CheckPlayerControls()` bevægelsen over.

`Tools → AI → Spiller → Desktop-tilstand` vender flaget for begge rigs
(`Assets/Editor/Setup/DesktopModeSetup.cs`).

Styring uden headset: WASD gå, Q/E drej, hold højre musetast for at se
rundt, Alt/Ctrl hæv/sænk øjenhøjde, X/B højre/venstre grip (grib), Z/V
højre/venstre trigger, F teleport, **Tab klipbordet** (tilføjet i
`ToggleObjectOnControllerButton`, feltet `KeyboardKey`).

`Assets/Scripts/DesktopInput.cs` lægger oven i: **Shift løb, Space hop**
(skrives ind i InputBridge som A-knap og B-tryk, så de følger rigets
`SprintInput`/`JumpInput` — derfor gør de intet i Himlen), og **venstre mus
holdt nede tager fat i det man klikker på** (op til 5 m), slip giver slip.
Ting i en SnapZone tages ud via `SnapZone.GrabEquipped`, ligesom en hånd i
VR. Samme klik trykker på **lærred-knapper** (klipbordet: UI har ingen
collidere, så strålen skydes mod hver knaps plan og testes mod dens rect) og
på **fysiske `BNG.Button`** (`OnButtonDown`, `OnButtonUp` når musen slippes).
En kort prik viser hvor man klikkede: grøn = ramte noget, hvid = intet. Scriptet opretter sig selv (`RuntimeInitializeOnLoadMethod`) og gør
intet med headset på. Det har `DefaultExecutionOrder(-40)`: efter
InputBridge (-50), før Grabber og SmoothLocomotion (0).

Uafprøvet pr. 17. dec 2026: om klipbordets knapper kan rammes med
`UIPointer` når hænderne står fast foran kameraet, og om et Windows-build
med `Initialize XR on Startup` falder pænt tilbage til fladskærm når der
ikke er nogen OpenXR-runtime/headset.

**SteamVR som runtime (25. dec 2026):** på hjemmecomputeren var SteamVR den
aktive OpenXR-runtime, og venstre menu-knap nåede ikke frem til spillet.
Klipbordet kan derfor også åbnes med **X** (`ExtraButton` på
`ToggleObjectOnControllerButton`). Tjek linjen AKTIV RUNTIME i `.ai/xr-runtime.txt`.

## RollMyBall (torus-banen, bygget 24. dec 2026)

Idéen: banen er en kæmpe torus på højkant der langsomt drejer, med tyngdekraft
ind mod røret. Kuglen triller på indersiden, men kan trille rundt til
ydersiden, hvor omkredsen er større og farten derfor højere.

- `Assets/Scripts/TorusRun.cs` er hele spillet. `Assets/Editor/Setup/TorusRunBuilder.cs`
  bygger scenen: **Tools → AI → RollMyBall → Byg torus-banen**. Den kan køres
  igen, men erstatter alt under objektet `RollMyBall - torus`. Log: `.ai/rollmyball.txt`.
- **Ingen fysik.** Kuglens plads er to vinkler og en højde. Tilføj ikke
  Rigidbody eller MeshCollider.
- **Verden drejer, ikke spilleren.** Torussen ruller under en kugle der står
  stille, så spillerens "op" aldrig ændrer sig (køresyge i VR).
- Scenen har intet rig. Den bruger `PlayerRIG` fra `TheBackgroundScene` og
  sætter `SmoothLocomotion.AllowInput = false` imens. Slå ikke komponenten
  fra: så flytter BNG's `VREmulator` selv spilleren. Køres scenen alene,
  bruges et testkamera.
- **Vejen ud:** portalen "Hjem" dukker op ved siden af kuglen én gang pr. omgang (med vilje svær at få øje på, se `exitHints`),
  og efter "SLUT" rejser B-knappen hjem. Holdes B inde i 1,5 sek., virker det også midt i spillet. Begge bruger `homeScene`.
- **Puljen:** guldmønter giver XP og blå giver TID, men kun hvis man triller ud gennem
  portalen. Dør man, eller bruger man B, er puljen tabt. Spillerens gamle XP og Tid røres
  aldrig. Liv i minispillet er adskilt fra spillerens.
- **Torussen vokser uden loft** (`growth`, renters rente). Kun meshet skaleres; ting på banen
  flyttes med `basePos * growth` og vokser kun lidt (`ThingScale`), så de kan ses i tide. Alle meter-mål langs røret skal
  ganges med `growth`. Planeterne skaleres med, så de ikke bliver slugt. Meshet laves fint
  ved start (`FineTorus`), og det drejer ikke: teksturen glider hen over det.
- **Mønter er sjældne** og lægges ud foran kuglen (`DropCoin`), ikke på forhånd.
- **Verdener:** `ObstacleType.from` er sekundet hvor en ting låses op. Listen ligger i
  `Worlds()` i byggeren (**Tilfoej verdener med elevernes modeller**), som springer modeller
  over med mere end 12 dele eller 12.000 trekanter. Pointene ganges op hvert 30. sekund.
- **Spøgelset** er den bedste tur (10 målinger i sekundet), gemt som `rollmyball_rekord.json`
  i `Application.persistentDataPath`, altså pr. maskine og uden for git.
- **Kræfter:** magnet, skjold og slowmotion (`DropPower`, `Give`). Slowmotion bruger `tempo`,
  ikke `Time.timeScale`, så VR-hænderne ikke bliver langsomme.
- **Portalen frister:** hver gang den passeres uden at blive brugt, vokser puljen med `portalBonus`.
- Idéer til senere: point for at stryge tæt forbi, huller i torussen (og en tur inde i røret),
  en kugle der vokser og kan knuse ting.
- `BallControl.cs` og `FollowBall.cs` hører til det gamle forsøg og bruges ikke mere.

## JumpingScene (parkour, gjort spilbar 25. dec 2026)

Elevens bane er uændret. Alt nyt ligger på objektet `Parkour (VR)`, som
**Tools → AI → JumpingScene → Goer banen spilbar** laver (`ParkourBuilder.cs`, log i `.ai/parkour.txt`).

- **Hvorfor den var død:** scripts som `Elevator`, `Goal` og `PlayerFlytMed` venter på
  `OnCollisionEnter`. VR-spilleren er en `CharacterController`, og den udløser det ikke.
  `Assets/Scripts/ParkourRun.cs` spørger i stedet selv, hvad spilleren står på og rører ved.
  Samme fejl kan ramme andre scener med elevscripts.
- Tagget `Kill` er lava. Man sendes til sidste checkpoint, og tiden løber videre.
- Et nyt checkpoint giver 15 sek. TID, målene 60 og 120.
- Rekorder ligger i `PlayerPrefs` (`parkour_rekord_0` og `_1`), altså pr. maskine.

## Swarm (wave shooter, bygget forfra 25. dec 2026)

`Swarm` er lobbyen (våbenbord, skydeskiver, indstillinger, START), `SwarmRuntime` er banen.
**Tools → AI → Swarm → Byg lobby og bane** laver begge (`SwarmBuilder.cs`, log i `.ai/swarm.txt`) og kan køres igen.
Den erstatter kun `Swarm - lobby` og `Swarm - bane`; det gamle i scenerne er slået fra, ikke slettet.
**Proev Swarm nu** starter fra `TheBackgroundScene` og rejser selv til lobbyen.
Portalen i TutorialScenen er slået fra, indtil **Aabn portalen i TutorialScenen** køres.

- Kode i `Assets/Scripts/SwarmScript/Swarm*.cs`. De gamle (`Enemy`, `EnemySpawner`, `EnemyDamage`, `Life`) bruges ikke mere.
- **Fjenderne** og deres tal står i `Kinds()` i byggeren. Modeller uden animation (elevernes) hopper eller svæver.
- **Ingen NavMesh og ikke Blaze AI.** Fjenderne styrer selv uden om `SwarmGame.pillars`.
- Fjender ligger på laget `ignore-player-col`, så de ikke skubber til spilleren. BNG's våben rammer ikke det lag
  som standard; `SwarmPlayer.PrepareWeapons` retter det hvert sekund.
- `SwarmTarget` arver fra `BNG.Damageable`, så BNG's våben kan ramme uden at pakken ændres.
- **Edderkopper der går sidelæns:** InfinityPBR-prefabs har `Apply Root Motion` slået til. Det skal være fra. `SwarmEnemy`
  måler desuden retningen fra bagkrop til hoved og drejer modellen på plads. Prøv det samme i EdderkoppeLand.
- Nye objekter havner i den aktive scene, som er `TheBackgroundScene`. Instantiate skal derfor have en forælder i egen scene.
- Drab giver XP og TID med det samme. Død fører til Himlen (`deathLeadsToHimlen`), sejr tilbage til lobbyen.
- Rekorder: `PlayerPrefs` `swarm_rekord_0` til `_2`, én pr. sværhedsgrad.
- **Lyd:** `Saet lyde paa` (`SwarmSoundSetup.cs`) finder lydene i InfinityPBR, BNG, Blaze, Gaia og `Audio/Sounds` og sætter
  dem på uden at bygge scenerne om. Styrkerne er sat efter målt lydstyrke. `SwarmSounds` afspiller dem i 3D; skridt viger for
  vigtigere lyde. Væsner uden lydfiler (ugle, hjerne-æg, dino, flodhjørning) får beregnede lyde fra `SwarmSynth`.

## Våben-gimmick (1. jan 2027 - uafprøvet)

Peger man et skydevåben mod eget hoved og trykker af, kommer der ikke et skud, men én af fem tilfældige ting: banan (10 sek.),
konfetti, sæbebobler, et flag eller at våbnet hopper ud af hånden. Det koster ikke liv og giver ikke XP.
Kode: `Assets/Scripts/VaabenGimmick.cs`. Starter selv (`RuntimeInitializeOnLoadMethod`), intet skal sættes i scenerne.

- Virker på alle `BNG.RaycastWeapon`. BNG er ikke ændret: affyringen låses ved at sætte `FiringRate` og `SlowMoRateOfFire` til 1e9.
- **Justering:** `Assets/Resources/VaabenGimmick.asset` (drejning, flytning, størrelse, til/fra, `visAltid` til test).
  Kan ændres i Play og bliver gemt. Alt måles fra løbet: X højre, Y op, Z frem.
- **Egne udfald:** komponenten `VaabenGimmickEvent` på et objekt i en scene (prefab, lyd, UnityEvents). Gælder, så længe
  scenen er åben; i `TheBackgroundScene` gælder den alle steder.
- Ny indbygget effekt i kode: et navn i `Kind`, en coroutine, en linje i `Play()` og i `Choose()`, og `Valg` i indstillingerne
  (samme rækkefølge som `Kind`).
- Lyde, banan og flag laves i koden. Følsomheden er `HeadRadius` og `MaxDistance`.

## EdderkoppeLand (bygget om 26. dec 2026 - uafprøvet)

En stue til at øve sig på edderkoppefobi i små skridt. **Tools → AI → EdderkoppeLand → Byg stuen** laver objektet
`EdderkoppeLand - ny` (`EdderkoppeBuilder.cs`, log i `.ai/edderkoppeland.txt`) og slår det gamle forsøg fra. Stuen er urørt.
**Proev nu** starter spillet derinde. Knappen på klipbordet åbnes med **Aabn knappen paa klipbordet**.

- **Reglen for alt derinde:** brugeren har styringen. Intet sker uden et tryk, alle kan sendes væk på et øjeblik, nye edderkopper
  dukker op langt væk, og de holder den afstand niveauet lover. Lyd er fra som standard. TID står stille. Tilføj ikke chok.
- **Styring:** højre joystik ind = flere (når man slipper), venstre = færre, hold venstre = alle væk, hold højre = lyd.
  Tastatur: PageUp og PageDown. Panelet med knapper blev droppet 26. dec.
- `EdderkoppeRum.cs` styrer niveauer og input. Trinene står i `Levels()` i byggeren.
- `EdderkoppeKryb.cs` kravler med stråler på usynlige flader (laget `ignore-player-col`), også på vægge og møbler. Ingen NavMesh.
- `EdderkoppeWander`, `EdderkoppeAnimation`, `EdderkoppeSpawner` og `NiveauKnap` hører til det gamle og bruges ikke mere.

## TroldeStudiet (første version, 1. jan 2027 - uafprøvet i Unity)

Et tv-studie med referencer til Troldspejlet, ikke en kopi af et bestemt studie. Omdrejningspunkt for næste skoleårs projekt:
eleverne laver 3D-modeller, film og anmeldelser, små spil og hvad de selv finder på. Det starter med vilje lidt for tomt.
**Tools → AI → TroldeStudiet → Byg studiet** laver scenen (`TroldeStudieBuilder.cs`, log i `.ai/troldestudiet.txt`) og lægger den
i Build Settings. **Proev nu** starter den. Vejen ind er en portal og en knap på klipbordet (Mads, 1. jan 2027).

- **Kan bygges igen**, men så laves alt under objektet `TroldeStudiet` om. Ting under `Elevernes ting` bevares med navn, film og plads.
- **Sæt en elevs model ind:** åbn scenen, vælg modellen i Project-vinduet, **Saet valgte modeller paa hylden → (hjørne)**.
  Ret navn, elev, film og replik på `TroldeTing` i Inspector. Højst 60.000 trekanter.
- **Anmelderbordet** (`TroldeStudie.cs`): en ting i bordets SnapZone giver nedtælling, ON AIR, film på skærmen og en replik. Uden film vises
  standardfilmen, og mangler den også, et testbillede. `Assets/Film` er ikke i git.
- 5 hjørner med 8 pladser. Pladserne hedder fx `Fantasy 3`; 1-4 er nederst, 5-8 øverst (bedst til høje ting).
- Værten er Mads' egen stentrold. Ingen kopi af den rigtige vært. Modellerne i `Assets/Models/TroldeStudiet` er i meter med nulpunkt i bunden.
- De 54 spillekort kan gribes hver for sig. **Goer spillekortene gribbare** retter kun dem, uden at bygge om.
- **Skattene** (gamle elevers modeller): Patriks runde ramme er troldespejlet, Inuks tronstol, krone på guldtrolden, bogreol, OliverBs drage
  og 11 ting på hylderne. **Saet skattene ind** lægger dem i den scene, der står, uden at bygge om. Tunge modeller har lette kopier i
  `Assets/Models/TroldeStudiet/Skatte`. Det gamle spejl er slået fra, ikke slettet. Ingen `crowd-cheer` (Mads).
- **Skjulte kameraer i modeller:** `Halloween!.fbx` har et kamera og fire lamper fra Blender med indeni. Kameraet tegner scenen en
  ekstra gang. Byggeren slår den slags fra (`Quiet`), og **Goer studiet lettere** retter en færdig scene. Det er en sandsynlig
  grund til, at modellen også brækkede galleriet 15. dec 2026. `GalleriBygger` gør det ikke endnu.
- TID står stille i studiet. Lyset kommer fra lamperne og `SwarmAmbience` (nat).
- **Senere:** verdener bag spejlet, kameraskift og kontrolrum (kun ét live kamera ad gangen), trold med skelet.

## Røgsky (1. jan 2027 - uafprøvet)

`Assets/Prefabs/Roegsky.prefab` (`Roegsky.cs`) lægges i `SpawnOnDeath` på en `Damageable` og finder selv størrelsen. Bruges af de tre
billedrammer (4), (5) og (6) i `TutorialScenen`. De spawnede før en `TeleportDestination`, men en tom plads i
`ActivateGameObjectsOnDeath` standsede koden med en fejl, så det aldrig skete.

## TroldeHulen (første version, 1. jan 2027 - uafprøvet i Unity)

Hulen bag Patriks runde spejl. **Tools → AI → TroldeHulen → Byg hulen, og aabn spejlet** (`TroldeHuleBuilder.cs`, log i
`.ai/troldehulen.txt`) laver scenen, lægger den i Build Settings og sætter en portal på spejlet i `TroldeStudiet`. Intet andet i
studiet røres. Kan bygges igen: alt under `TroldeHulen` laves om, `Elevernes ting` bevares.

- **Portalen** er `TroldeSpejl.cs` (felt `til` = scenenavn). Det man holder, kommer med. Brug den også til elevernes egne verdener.
- **Podier:** syv til store ting. **Saet valgte modeller paa podierne** skalerer til 2,1 m. Navn og elev rettes på `TroldeTing`.
- **Alle svampe** er fra Mads' `Svamp.fbx` (Vegitation 1-6) med hans tre teksturer, som også lyser. Aksels bro går over åen.
- **Syngesvampene** (seks langs åen) spiller en femtoneskala, når man rører dem eller går helt hen til dem. `TroldeHule.cs`.
- **Byg den ikke igen uden at spørge:** Mads har selv flyttet svampene i scenen (2. jan 2027), og det forsvinder ved en ny bygning.
- **UV-map:** `Giv klippen UV-map` retter kun mesh-filerne, ikke scenen. 1 UV = ca. 4,3 m. Væggen gentager 16 gange rundt, så brug hele tal i Tiling X.
- **Troldekrystallen** (`TroldeKrystal.cs`, menuen `Saet krystallen ind`): løftes den af soklen, skifter hele scenen til `Traadnet.mat`, til den sættes tilbage. Eget rod-objekt `Krystalsokkel`. Undtagelser står i `beholder`, og skilte bliver altid. Traadnet bruger en geometry shader: PCVR, ikke Quest alene.
- Klippen er lavet i koden (`Shell` og `FloorY`), delt i 8 + 4 stykker, fordi et objekt højst får 8 lamper i PCVR.
- Stemningen (mørke, tåge, ildfluer) kan skrues på `TroldeHule` i Inspector.
