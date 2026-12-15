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

**Udstillingsstykker simuleres ikke, og det er ikke til diskussion.**
Modellen er kinematisk, uden tyngdekraft, og dens Grabbable staar paa
`GrabPhysics: 1` (`Kinematic`). Samme opsaetning som de fungerende
`GrabbableBallArm`-objekter i TutorialScenen.

Grunden: en importeret FBX kan have hundredvis af dele og dermed hundredvis
af `MeshCollider`s. `maze.fbx` i Patrik-mappen har 407 renderere. Laegger man
én `Rigidbody` paa roden, bliver det ÉT fysiklegeme med hundredvis af
kontaktpunkter, der falder ned paa soklen. PhysX bruger al tiden paa at loese
dem, appen leverer ikke frames, og kompositoren viser et frosset billede som
den reprojicerer - hvilket ser ud som om oejnene er byttet om.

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

**Materialeoptælling (målt 15. dec 2026).** Det er tallet der afgør omfanget:

| Shader | Materialer | Konverteres automatisk? |
|---|---|---|
| Unitys indbyggede (Standard m.fl.) | **592** | ja, af URP-konverteren |
| Gaia `PW_General_Deferred` / `_Forward` | 33 | nej — Procedural Worlds har egne URP-udgaver |
| AZURE Nature `AN_Surface` / `AN_Vegetation` | 34 | nej — skal undersøges |
| Crest (Ocean + OceanInputs + eksempler) | ca. 30 | nej — Crest har en separat URP-udgave |
| BNG `ColumnGlow` | 7 | lille, kan skrives om i hånden |
| TextMesh Pro SDF-Mobile | 2 | ja, TMP følger med |

I alt 752 materialer, hvoraf **79 procent er indbyggede** og klares af
konverteren. Risikoen ligger i de tre pakker: Gaia, AZURE Nature og Crest.
Crest er desuden allerede én gang årsag til at XR var dødt (se Crest-fælden),
så den fortjener særlig opmærksomhed.

Unity har en skill til netop dette: `migrate-birp-to-urp` i `unity:using-unity`.
Brug den frem for at improvisere.

Besluttet 8. dec 2026 at lade det ligge til VR kører. Et pipeline-skifte med
Gaia, Crest, MapMagic og InfinityPBR i projektet er et selvstændigt stykke
arbejde med materialekonvertering. Bemærk at Built-in er markeret deprecated
fra Unity 6.5; projektet er på 6.3, så der er ingen hast.
