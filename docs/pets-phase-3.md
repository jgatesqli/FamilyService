# Pets, phase 3: habitats, levels and more pets

Design for the next round of the pets feature. All seven steps are built (see section 13). Numbers marked *(tunable)* live
in one place (`PetCatalog` on the server) so they are easy to adjust after the family has played with it.

## Where we are today (phase 2)

- Each family member can adopt **one** pet with coins (9 species × 3 color skins).
- Pets are **happy** when fed and watered today, **sad** after missing a whole day.
- Food costs 5 coins, water 2. Neither gives anything beyond keeping the pet happy.
- Pets poop 3–5 times a day (worked out from the pet and the date, nothing stored until scooped). Each pile
  scooped pays 2 coins; leftover piles vanish at midnight.
- Every pet in the family wanders across the home page and the bottom of the screensaver at the same time.
- Tricks are shown with unlock levels (1 / 3 / 6), but levels don't exist yet.

## Goals for phase 3

1. **More than one pet per kid**, living in **habitats** (environments) the kid grows and decorates.
2. **Levels and XP** (1–100) earned by consistent good care, not by tapping a button 500 times.
3. **Fairer chores for pets**: free basic food, special food that gives XP, feed-all / water-all,
   one poop per pet per day with a cap per habitat.
4. **Consequences**: a pet neglected for several days runs away, and can be called back with a special treat.
5. **Releasing** a pet on purpose, permanently, behind a PIN check.
6. **A calmer home page**: only a few pets on screen at a time, taking turns.

---

## 1. Habitats

"Habitat" is the word used in the UI. In code it's `PetHabitat`, to avoid clashing with the .NET
`Environment` class.

| Rule | Value |
|---|---|
| Habitats per kid | Starts with **1** (free), up to **5** |
| Pets per habitat | Starts with room for **1**, expandable up to **10** |
| Most pets per kid | 5 × 10 = **50** |

### Growing a habitat *(tunable)*

Each expansion adds one pet slot for **250 coins**, from 1 slot up to 10.

Total to fill one habitat: 9 × 250 = 2,250 coins.

### Buying more habitats *(tunable)*

| Habitat | 1st | 2nd | 3rd | 4th | 5th |
|---|---|---|---|---|---|
| Cost | free | 250 | 500 | 750 | 1,000 |

A new habitat starts with room for 1 pet and the default background. The kid names it ("Backyard",
"Dragon Cave", ...), and can rename it later.

### Moving pets

A pet can move to another of the kid's habitats that has a free slot. Adopting asks which habitat
the new pet goes to. If they're all full, it offers "Make room" (expand) or "Buy a new habitat".

---

## 2. Backgrounds

Every habitat has a background (sky + ground). Options:

| Background | Look |
|---|---|
| **Auto** (default) | Follows the live weather (rain, snow, clouds, clear) and the season, plus day/night |
| Sunny | Bright blue sky, green grass |
| Rainy | Gray sky, animated rain, puddles |
| Snowy | Falling snow, white ground |
| Fall | Orange sky tones, falling leaves, brown/orange grass |
| Summer | Warm sky, sun, flowers in the grass |
| Winter | Pale sky, frosty ground, bare-tree silhouettes |

- The **home page** and **screensaver** always use *Auto*, so the pets match the weather card next to them.
- Backgrounds are drawn the same way as the pets (SVG + CSS), so they need no image files and scale to any
  screen. Weather effects (rain, snow, leaves) are light CSS particle animations, and are turned off for
  "reduce motion".
- All backgrounds are free to start with. Premium ones (space, underwater, candy land) could come later.

---

## 3. Decorating (customize mode)

Each habitat has a **Customize** button that switches it into edit mode:

- A **tray** of decorations the kid owns (bought in the Pet Store, new "Habitat" section).
- **Drag** an item onto the scene to place it; drag to move it; tap to flip it left/right.
  A trash button returns it to the tray (no refund; it can be placed again).
- Items sit on one of two **lanes**: *back* (behind the pets) or *front* (in front, smaller items only).
  Pets walk between the lanes.
- **Done** saves. Pets keep wandering in edit mode, for fun.

### Decoration slots

Habitats "start small": 3 decoration slots, plus 2 more for every expansion (max 21 at 10 pets).

### Starter catalog *(tunable)*

| Item | Coins | | Item | Coins |
|---|---|---|---|---|
| Small rock | 10 | | Pine tree | 40 |
| Big rock | 20 | | Oak tree | 40 |
| Bush | 15 | | Palm tree | 50 |
| Flowers | 15 | | Pond | 60 |
| Mushroom | 15 | | Pet house | 75 |
| Log | 20 | | Fence | 25 |
| Cactus | 25 | | Snowman | 30 |
| Fire hydrant (for the truck) | 20 | | Web corner (for spiders) | 25 |

Items are bought once and owned by the kid; they can be placed in any of their habitats.

---

## 4. Care, XP and levels

### Food and water

| Action | Coins | XP | Limit |
|---|---|---|---|
| **Basic food** | free | 0 | Counts as "fed today" |
| **Special food** | 5 | **40** | Once per pet per day (also counts as fed) |
| **Water** | free | **10** | Once per pet per day |
| **Play** | free | **10** | 3 XP-earning plays per pet per day, at least 1 hour apart |
| **Poop scooped** | earns 2 | **10** (to the pet that made it) | 1 per pet per day (pets poop once a day) |

- Water becomes **free** (it was 2 coins), since basic food is free too. Food and water are about care;
  coins come from chores, and special food is the coin sink.
- **Feed all** and **Water all** buttons on each habitat tab (and on the "All pets" summary). *Feed all*
  asks "Basic (free)" or "Special (5 coins each, N pets = X coins)" and only charges for pets that haven't
  eaten today.
- **Play**: tapping *Play* on a pet makes it do one of its unlocked tricks. Plays past the daily limit still
  do the trick (it's fun), they just don't earn XP. The pet card shows "Played 2/3 today".

**Most XP per pet per day: 90.** Every source is once-a-day or capped, so tapping repeatedly gives nothing
extra. The server enforces every limit; the buttons only reflect them.

### Level curve

Total XP needed to reach level **L**: `xp(L) = floor(8 × (L − 1)^1.5)`

| Level | Total XP | Days at full care (90/day) | Days at good care (~70/day) |
|---|---|---|---|
| 2 | 8 | day 1 | day 1 |
| 10 | 216 | 3 | 4 |
| 25 | 940 | 11 | 14 |
| 50 | 2,744 | 31 | 40 |
| 75 | 5,092 | 57 | 73 |
| 100 | 7,880 | **88** | **113** |

So a well-cared-for pet reaches 100 in about 3 months. Early levels come quickly, which feels good for kids.
Level 100 is the max for now; XP past it is still recorded so the cap can be raised later.

### Growing

Pets get a little bigger as they level up: `scale = 0.85 + 0.35 × (level − 1) / 99`, from 85% at level 1 to
120% at level 100. The playground leaves room so the biggest pets still fit.

### Tricks

Trick unlock levels move to fit the 1–100 range: **1, 10, 25** for the current three tricks, leaving room
for new tricks at 50 / 75 / 100 later. Locked tricks show a lock and "Unlocks at Lv 25".

### Level-up moment

When an action pushes a pet to a new level, show a quick celebration: "Sparky reached level 12!" with a
burst of stars, and the new trick if one unlocked.

---

## 5. Poops (reworked)

- Each pet poops **once a day**, at a random time between 7am and 11am and a random spot (worked out from the
  pet and the date, so every pet's is different). A background job checks every 5 minutes and drops the pile in.
- Piles now **stay until scooped** (they no longer vanish at midnight). There's **no cap** for now; a pet that
  isn't looked after runs away within 4 days, which limits the pile-up.
- Scooping pays **2 coins** to whoever scoops (owner or parent) and **10 XP** to the pet that made it.
- A messy habitat (5 or more piles) shows a little stink cloud, and its pets' mood line says "It's getting stinky
  in here!" There's no other penalty, for now.

Because piles now last past one day, they're stored: a `PetPoop` row per pile (habitat, pet, date,
position, scooped-at). A unique (pet, date) key guarantees one poop per pet per day.

---

## 6. Moods and running away

Mood comes from the last time the pet was fed **and** watered, counted in household days:

| Days since last fed or watered | Mood | Shown as |
|---|---|---|
| 0 (today) | Happy | Heart |
| 1 | Happy, hungry/thirsty | Heart + bowl/drop icons |
| 2 | **Sad** | Sad face, slow walk |
| 3 | **Very sad** | Tears, red warning: "Sparky might run away tomorrow!" |
| 4 | **Ran away** | Gone from the scene; its slot shows "Sparky ran away" |

- The owner (and parents) see warnings on the My Pets page, and a badge on the menu item from "very sad"
  on.
- A background job (like the one that creates repeating chores) checks every hour and moves pets that hit
  day 4 into **ran away** status, with an Audit Log entry.

### Ran away is a status, not a delete

- The pet keeps its **name, skin, XP and level**, and **keeps its slot** in the habitat, so there's always
  room for it to come back.
- In the habitat, the pet no longer wanders, poops, or shows on the home page and screensaver. Its slot card
  shows a faded outline of the pet, "Sparky ran away" and when, plus two buttons:
  - **Call Sparky back**: buys a **come-back treat** and feeds it. The treat costs the same as adopting that
    species new (a cat 100, a snake 175, a monster truck 300, ...). Sparky returns fed, watered and happy,
    with all its XP. The pet's owner pays, even when a parent does it.
  - **Release**: frees the slot for good (see below).
- A ran-away pet can be called back any time; there's no deadline.
- The come-back treat isn't sold on its own; it only appears on a ran-away pet's card.
- Feed all / water all skip ran-away pets.

---

## 6b. Releasing a pet

Kids (and parents) can release a pet on purpose, for example to free a slot for a new one. Ran-away pets can
be released too.

1. "Release Sparky" from the pet's "⋯" menu (or the ran-away card).
2. A confirm window, in plain words: **"Releasing Sparky is permanent. Sparky and all their levels will be
   gone forever and you won't get any coins back."** with **Cancel** (default) and **Release forever**.
3. Then a **PIN pad**: the person releasing enters their own 4-digit PIN, on every device (not just the
   family display). A wrong PIN counts toward the normal login lockout.
4. The pet is **deleted** (along with its uncollected poops). The Audit Log keeps a line ("Jaxon released
   Sparky the Cat, level 23"), and the coin history still shows the original adoption.

Who can release: the pet's owner, or a parent (with the parent's own PIN).

---

## 7. Home page and screensaver: pets take turns

With up to 50 pets per kid, showing everything at once doesn't work. Instead:

- At most **4 pets** on screen at a time on the home page (**3** on the screensaver strip) *(tunable)*.
- A pet **walks in** from the left or right edge, wanders and maybe does a trick for **20–40 seconds**,
  then **walks off** the other side and is gone.
- The next pet comes in a couple of seconds later. The order rotates **fairly across owners**
  (Jaxon's pet, then Chris's, then Dawson's, ...), cycling through every family pet before repeating, with
  a shuffle each round so it never feels scripted.
- Sad and very sad pets get **extra turns**, a gentle nudge on the kitchen screen.
- Name tags stay (name, mood, hungry/thirsty).
- Background: *Auto* (weather + season).

This is a new mode of the existing `PetPlayground` component (`rotate` with `max-on-screen`); the store
and habitat views keep the "everyone wanders" mode.

---

## 8. My Pets page (habitat tabs)

```
 ┌──────────┬────────────┬─────────────┬──────────────────────┐
 │ Backyard │ Dragon Cave│  Pond (3/4) │  + New habitat (250) │
 └──────────┴────────────┴─────────────┴──────────────────────┘
 ┌─────────────────────────────────────────────────────────────┐
 │  [scene: background, decorations, pets wandering, poops]    │
 │                                                             │
 └─────────────────────────────────────────────────────────────┘
  [Feed all ▾] [Water all] [Customize] [Make room: +1 slot (250)]

  Pets in Backyard (3 of 4)
  ┌───────────────┐ ┌───────────────┐ ┌───────────────┐ ┌──────────┐
  │  Sparky  Lv12 │ │  Bubbles Lv 4 │ │ (Rex)    Lv30 │ │  Empty   │
  │  ███████░ XP  │ │  ██░░░░░ XP   │ │  ████░░░ XP   │ │  slot    │
  │  ♥ fed ✓ 💧✓  │ │  sad 🍖 💧    │ │  ran away     │ │ [Adopt]  │
  │ [Feed][Water] │ │ [Feed][Water] │ │ [Call back    │ │          │
  │ [Play 2/3] ⋯  │ │ [Play] ⋯      │ │   (150)] ⋯    │ │          │
  └───────────────┘ └───────────────┘ └───────────────┘ └──────────┘
```

- One **tab per habitat** (name + "3/4" pets). The last tab is **"+ New habitat (price)"** until the kid
  has 5.
- Tabs scroll sideways on phones.
- The "⋯" menu on a pet: rename, move to another habitat, see tricks, release.
- Kids see their own habitats. Parents get a member picker at the top to look at (and care for) any kid's
  habitats. The family display shows a picker too, and acting asks who you are, like chores.

---

## 9. Pet Store changes

- **Pets** section: unchanged, but "Adopt" asks which habitat, or offers to make room.
- New **Habitat** section: decorations, "Make room" (expand) and "New habitat".
- **Food & water** section: Basic food (free), Special food (5), Water (free). Bought straight from the pet
  card, as now; no separate inventory for food.
- Treats and toys stay "coming soon" (toys could later raise the daily play limit while they last).

---

## 10. Data model

New / changed tables (EF Core migration). Existing data is migrated automatically.

```
PetHabitat        Id, OwnerUserId, Name, SortOrder, Capacity (1–10), Background ("auto" | "sunny" | ...),
                  CreatedAtUtc
PetDecoration     Id, OwnerUserId, ItemId ("oak-tree"), HabitatId? (null = in the tray), X (0–100 %),
                  Lane ("back" | "front"), Flipped, PurchasedAtUtc
PetPoop           Id, HabitatId, PetId, Date, X (%), AppearedAtUtc, ScoopedAtUtc?, ScoopedByUserId?
                  unique (PetId, Date)
Pet (changed)     + HabitatId, + Xp, + LastSpecialFoodOn (date), + PlaysToday / PlaysOn / LastPlayAtUtc,
                  + Status ("active" | "ran-away"), + RanAwayAtUtc?;
                  drop OwnerUserId-unique index; drop PoopsScoopedOn / PoopsScooped
                  (released pets are deleted; their poops cascade)
CoinTransaction   new kinds as needed (Purchase is reused for habitats and decorations)
```

**Migration of existing data:** every member who has a pet gets a habitat called "Home" (capacity 1,
background auto) and the pet moves into it with 0 XP (level 1). Today's poop scoop state is dropped; it only
lasted until midnight anyway.

Level is not stored; it's computed from XP, so changing the curve never needs a data fix.

## 11. API sketch

```
GET    /api/pets                          family pets (for home/screensaver), prices, catalog
GET    /api/pets/habitats?ownerId=        a member's habitats with pets, poops, decorations
POST   /api/pets/habitats                 buy a new habitat              { name }
PUT    /api/pets/habitats/{id}            rename / background            { name, background }
POST   /api/pets/habitats/{id}/expand     +1 pet slot (charges coins)
PUT    /api/pets/habitats/{id}/layout     save customize mode            [{ decorationId, x, lane, flipped }]
POST   /api/pets                          adopt                           { species, skin, name, habitatId }
POST   /api/pets/{id}/feed                { kind: "basic" | "special" }
POST   /api/pets/{id}/water
POST   /api/pets/{id}/play                -> { trick, xpGained }
POST   /api/pets/{id}/move                { habitatId }
POST   /api/pets/habitats/{id}/feed-all   { kind }  -> per-pet results + total cost
POST   /api/pets/habitats/{id}/water-all
POST   /api/pets/poops/{poopId}/scoop
POST   /api/pets/decorations              buy a decoration               { itemId }
POST   /api/pets/{id}/call-back           come-back treat for a ran-away pet (charges its species price)
POST   /api/pets/{id}/release             { pin }  -> deletes the pet after checking the caller's PIN
```

Responses include each pet's XP, level, XP-to-next, today's limits used (fed/special/watered/plays) and
mood, so the client never has to recompute the rules.

## 12. Background job

A `PetCareService` (hosted, hourly, like `ChoreGenerationService`):

1. Creates today's poop for each pet whose poop time has passed (skipping full habitats).
2. Moves pets that hit the run-away threshold into ran-away status and writes the audit entry.
3. Sends the `pets` realtime update when anything changed.

All rules are pure functions in `PetRules` (XP curve, level, mood, run-away, poop time, play limits) with
unit tests, the same as the current mood and poop rules.

---

## 13. Build order

Each step is shippable on its own:

1. **Levels and XP**: XP fields, level curve, growth scale, basic/special food, free water, play with limits,
   level-up celebration, rescaled trick levels.
2. **Habitats and multiple pets**: habitats table + migration, tabs on My Pets, adopt into a habitat, expand,
   buy habitats, move pets, feed all / water all.
3. **Poops reworked**: stored piles, once a day, 5 per habitat, XP for scooping.
4. **Running away and releasing**: very-sad warnings, hourly job, ran-away status with call back, release
   with confirm + PIN.
5. **Home page and screensaver rotation**: max on screen, enter/exit, fair rotation.
6. **Backgrounds**: auto weather/season, fixed themes, particle effects.
7. **Customize mode**: decoration catalog and store section, tray, drag-and-drop editor, layout save.

## 14. Decisions

- **Habitats**: free, 250, 500, 750, 1,000 (5 total). **Slots**: 250 each, up to 10 per habitat.
- **Running away**: a status, not a delete. The pet stays in its slot and can be called back any time with
  a come-back treat that costs the same as adopting that species new.
- **Releasing**: allowed for the owner or a parent. Permanent (the pet is deleted), and only after a clear
  "this is permanent" confirm and the person's PIN.
- **Parents' pets**: same rules as everyone else.
- **Who pays for care**: the pet's owner pays for food, water and treats, even when a parent does the feeding.
- **Poops**: once a day per pet, between 7am and 11am, at a time and spot worked out from the pet and the date,
  so each pet's is different. No per-habitat cap for now.
- **Who pays for habitats, room and decorations**: the owner, like care. Parents can do it for a kid from the
  kid's My Pets page.

## 15. Still open

- **Prices in practice**: the habitat, slot and special-food prices depend on how many coins chores pay out.
  Worth a check after a week or two of real use.
