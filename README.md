# POV-Celestial-Skills

Celestial visuals for Path of Valheiman in Valheim. This client-side mod changes visuals, not damage, targeting, range, duration, or resource costs.

## Original vs. Celestial

Original is on the left; Celestial is on the right.

### Comet

![Comet — Original vs. Celestial](https://i.imgur.com/Q7HPxhn.gif)

### Answering Heat

![Answering Heat — Original vs. Celestial](https://i.imgur.com/N1JjGWH.gif)

### Summoned Skeletons

![Summoned Skeletons — Original vs. Celestial](https://i.imgur.com/tej3RGq.gif)

### Cyclone

![Cyclone — Original vs. Celestial](https://i.imgur.com/ZnM5xDc.gif)

### Eikthyr's Spark

![Eikthyr's Spark — Original vs. Celestial](https://i.imgur.com/fi2OJaz.gif)

### Hydrosphere

![Hydrosphere — Original vs. Celestial](https://i.imgur.com/Uboev7n.gif)

| Skill | Celestial look |
| --- | --- |
| Answering Heat | A terrain-following nebula and violet-gold swirls |
| Comet | A falling star, glittering wake, and stardust impact |
| Summoned Skeletons | Golden bones wrapped in soft stardust |
| Cyclone | A purple-and-gold rim with faint inner wisps, visible only while spinning |
| Hydrosphere | A black hole with an animated accretion disk and inward-spiraling dust |
| Eikthyr’s Spark | Lightning travels along constellations on the opening strike and enemy-to-enemy jumps |

## Install and use

Install [Path of Valheiman](https://thunderstore.io/c/valheim/p/treextr/PathOfValheiman/) and its dependencies, then install this mod and launch Valheim modded. For a manual install, extract the DLL into your profile’s `BepInEx/plugins` directory.

Open **F9** in-world, select an effect, and choose **Celestial**. Choose **Original** to keep the stock visuals. Answering Heat also offers a ground opacity slider in Celestial mode.

BepInEx generates `BepInEx/config/povspellcosmetics.cfg` on first launch. In its `[Interface]` section, change `Hotkey = F9` to another Unity key name (for example, `F8`). The panel defaults to `Scale = 2` and shrinks to fit small screens. Restart Valheim after editing the config file. Earlier Answering Heat profiles set to Hidden migrate to Original.

If you installed the earlier PoVSpellCosmetics development build, remove its DLL before installing this release. The old BepInEx plugin ID is retained so existing settings still work.

Tested with Valheim **1.0.32**, Path of Valheiman **7.6.6**, and Jötunn **2.30.2**. Future PoV updates can change the visual hooks; if a cosmetic stops activating, switch it to Original and include the version and BepInEx log when reporting it.
