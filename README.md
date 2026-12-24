# WildWestTogetheR

A solo and multiplayer Wild West weapon shop game where players craft and sell weapons to earn money while managing shifting relationships with three rival gangs.

## Team

| Name | Student No | GitHub | Role |
|---|---|---|---|
| Eren Doğan | 230404036 | Eren7508 | Developer / 3D Art / Unity Integration |
| Muhammet Raşit Algan | 230404026 | algnrasit | 3D Art |
| Efe Ali Işık | 240404017 | goofydooferson | Sound Design & Recordings |

---

## Concept

**WildWestTogetheR** is a Wild West shop and gang-diplomacy game playable both solo and in multiplayer. Players craft weapons, put them up for sale, and earn money from visiting cowboys who belong to one of three gangs in the world. Gang relationships shift dynamically—sometimes positive, sometimes negative—and selling weapons to a gang's enemy sours relations with that faction. As trust drops, customers become ruder, slam the counter when refusing/forfeiting purchases, attempt robberies, or launch gang invasions on the player's shop.

## Genre & Mood

Wild West shop simulation / management with an edge of tension and confrontation—warm and lively when business flows, gritty and hostile as gang friction escalates into rude customers, robberies, and shop attacks.

## Core Loop

Craft weapons → stock shelves → sell to cowboys at checkout (solo or co-op) → manage dialogue & gang reputation → survive robberies / gang invasions → review Day-End financial report & pay rent → reinvest & adapt trade.

## Controls

| Key / Input | Action |
|---|---|
| `WASD` | Move |
| `Mouse` | Look / UI interaction |
| `E` | Interact (pickup, production station, customer dialogue, checkout) |
| `1` / `2` / `3` | Customer dialogue choices (Polite / Rude / Ban) |
| `Space` | Fire |
| `ESC` | Close active panel / Open Pause Menu (Resume, Audio Settings, Return to Main Menu) |

## Scope

A focused Wild West shop and surrounding frontier area built around a repeatable trading, day/night cycle, and gang-tension loop (5–10 minutes per session). Not in scope: a massive open world, lengthy story chapters, or complex town-building systems outside the shop and immediate surroundings.

---

## Audio Vision & Design

- **World sound:** Atmospheric Wild West melodies paired with morning village/bird ambience, night ambience, subtle dog barks, creaking saloon doors, and wooden floorboards to bring the frontier shop to life.
- **Top 3 sounds:**
  1. **Shop & Checkout Foley / Feedback** (`foley_table_hit_01`, cash register, drawer open/close) — gives immediate tactile feedback to every sale, refusal, and crafting action.
  2. **Saloon Door & Wood Creaks** — anchors the player physically inside a wooden Wild West building.
  3. **Gang & Combat Audio** (dialogue mumbles, angry grunts, stick hits) — communicates escalating gang tension and danger clearly.
- **Variation & Mixing:**
  - Repeated sounds use random clip selection, randomized pitch (`0.95–1.05`), and per-event cooldowns via `MarketSfxPlayer`.
  - World sounds (doors, footsteps, wood creaks, dialogue mumbles, angry grunts, stick hits, table slams) use **3D spatial audio** (`Logarithmic` rolloff).
  - Music, ambience beds, UI clicks, drawer UI, sale feedback, and day-end feedback use **2D audio**.
  - Players can adjust **Master Volume** (`0%–100%`) and **Mute/Unmute** from Main Menu → **Settings** or In-Game → **ESC → Audio Settings** (persisted via `PlayerPrefs`).

---

## Sound List

| # | Sound | Category | Trigger | Where / When | 2D / 3D | Source | Why | Status |
|---|---|---|---|---|---|---|---|---|
| 1 | Table Slam (Checkout Forfeit) (`foley_table_hit_01.wav`) | Foley | Game state (`Forfeited` / `madAnimationStates`) | Checkout counter when customer refuses/forfeits purchase | 3D | Own recording - Team (`own recordings.zip`) | Tactile frustration feedback synced with mad animation | Implemented |
| 2 | Table Slam (Gang Anger) (`foley_table_hit_02.wav`) | Foley | Game state (`madAnimationStates`) | Before gang invasion escalation | 3D | Own recording - Team (`own recordings.zip`) | Emphasizes hostile gang escalation | Implemented |
| 3 | Drawer Open (`foley_drawer_open_01.wav`) | Foley | Key press (`E`) | Opening the Production / Supply Station UI | 2D | Own recording - Team (`own recordings.zip`) | Physical cabinet/drawer feel when accessing stock | Implemented |
| 4 | Drawer Close (`foley_drawer_close_01.wav`) | Foley | Key press (`ESC` / Close) | Closing the Production / Supply Station UI | 2D | Own recording - Team (`own recordings.zip`) | Completes cabinet/drawer interaction loop | Implemented |
| 5 | UI Button Click (`01_button_click.mp3`) | UI | UI click | All Main Menu and Pause Menu buttons | 2D | `UI SFX` pack | Clear, responsive menu navigation feedback | Implemented |
| 6 | UI Menu Open / Close (`07_menu_open.mp3`, `08_menu_close.mp3`) | UI | UI click / Key press (`ESC`) | Opening/closing Settings & Pause Menu | 2D | `UI SFX` pack | Distinguishes modal menu transitions | Implemented |
| 7 | UI Back / Cancel & Slider / Toggle (`04_back_cancel.mp3`, `09_toggle_on.mp3`, `11_slider_tick.mp3`) | UI | UI click / Slider drag | Returning to Main Menu, Mute toggle, Volume slider | 2D | `UI SFX` pack | Immediate feedback for settings & exit actions | Implemented |
| 8 | Saloon Door Open & Close (`01_Kapi_Door/*`) | Foley | Collision / Trigger (`OnTriggerEnter` / `Exit`) | Saloon swing doors when player or NPCs pass through | 3D | Kenney RPG Sounds / Freesound (`01_Kapi_Door`) | Grounds movement into and out of the shop | Implemented |
| 9 | Wooden Floorboard Creaks (`04_Tahta_Gicirti_Wood_Creak/*`) | Foley | Movement / Door swing | Walking on shop floorboards & door swings (random + cooldown) | 3D | Kenney / Freesound (`04_Tahta_Gicirti_Wood_Creak`) | Adds authentic old-wood saloon texture | Implemented |
| 10 | Customer Footsteps (`MarketCustomerAgent`) | Foley | Movement | NPCs walking through the shop | 3D | `Assets/Assetler/Sounds/DayNightSycle` | Spatial awareness of customers approaching | Implemented |
| 11 | Dialogue Mumbles (`dialogue_mumble_*.mp3`) | Voice / SFX | Key press (`E` / `1`) | Starting customer dialogue or polite response | 3D | `02_Konusma_Talking` | Gives voice presence to NPC conversations | Implemented |
| 12 | Angry Grunts (`12_Ofkeli_Homurtu_Angry_Grunt/*`) | Voice / SFX | Game state / UI choice (`2`, `3`) | Rude/Ban dialogue, robbery start, gang attack | 3D | `12_Ofkeli_Homurtu_Angry_Grunt` | Signals hostility and danger immediately | Implemented |
| 13 | Stick Hit (`06_Sopa_Vurma_Stick_Hit/*`) | SFX | Animation / Combat (`PlayHittingAnimation`, `BeatingPlayer`) | Gang members hitting the player with sticks | 3D | `06_Sopa_Vurma_Stick_Hit` | Impactful melee feedback during gang beatings | Implemented |
| 14 | Sale & Not-Sold Feedback (`03_Satis_Sale_Feedback/*`) | SFX | Game state (Checkout) | Completing a sale (`sold_*`) or failed/zero sale (`not_sold_*`) | 2D | `03_Satis_Sale_Feedback` | Rewarding cash-register / guitar feedback on sales | Implemented |
| 15 | Day-End Report Cue (`sold_western_guitar_slide.mp3` / `not_sold_negative_guitar_tone.mp3`) | SFX | Game state (`DayPhase.Night`) | When the Day-End financial report appears | 2D | `03_Satis_Sale_Feedback` | Marks end of business day & profit/loss | Implemented |
| 16 | Wild West Music Playlist (`MarketMusicPlayer`) | Music | Game state | Background music during shop gameplay | 2D | `Assets/Assetler/Sounds` | Sets Western atmosphere | Implemented |
| 17 | Morning Village / Bird Ambience (`morningLoop`) | Ambience | Game state (`DayPhase.Morning`) | Daytime ambient bed | 2D | Freesound / Pixabay (`DayNightSycle`) | Adds natural frontier liveliness | Implemented |
| 18 | Night Ambience & Dog Bark (`nightLoop`, `nightRandomClips`) | Ambience | Game state (`DayPhase.Night`, randomized) | Nighttime ambient bed + occasional distant dog bark | 2D | Freesound / Dragon Studio (`DayNightSycle`) | Establishes quiet, tense frontier night mood | Implemented |
| 19 | Wild West Harmonica (`morningRandomClips`) | Music | Game state (`DayPhase.Morning`, randomized) | Occasional daytime harmonica motif | 2D | Samuel Copier (`DayNightSycle`) | Reinforces Western frontier identity | Implemented |

*Category:* Ambience / Foley / SFX / UI / Music / Voice  
*Trigger:* UI click · Distance (3D) · Enter area · Key press · Collision · Movement · Speed · Game state  
*Source:* Own recording / Internet (link) / AI (tool + prompt)  
*Status:* Planned / Implemented / Final

---

## Gameplay Video

- **Gameplay Video:** [GithubGamePlay.mkv](GithubGamePlay.mkv) (2–3 minute gameplay showcase demonstrating key sounds, triggers, and interactions)

---

## Credits & Licences

- **Own Recordings (`Assets/Resources/Sounds/16_Own_Recordings/`):** Recorded by the team (`foley_table_hit_01.wav`, `foley_table_hit_02.wav`, `foley_drawer_open_01.wav`, `foley_drawer_close_01.wav` — 48 kHz, 16-bit, mono WAV).
- **Kenney RPG Audio (`RPGsounds_Kenney.zip`):** CC0 1.0 Universal (Public Domain) — doors, footsteps, creaks, coins.
- **UI SFX (`UI SFX.zip`):** Menu click, hover, open/close, toggle, slider, and cancel UI sounds.
- **Environment & Ambient Packs (`Assets/Assetler/Sounds/` & `01_`–`14_`):** Freesound / Pixabay royalty-free audio assets (including `subhamita-early-morning-sound-in-village`, `freesound_community-night-ambience`, `dragon-studio-dog-bark-sound`, `samuel_copier_country-wild-west-harmonica`, `alanajordan-if-i-live-to-see-it`, `mindfulliving-echoes-of-the-quarter`).
