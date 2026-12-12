# 出图提示词·《雪屋杂货铺》

规格以 `ART_BIBLE.md` 为准。每条提示词由 4 段拼成：

```
[STYLE] + [主体描述] + [机位/构图] + [TECH]       负面词：[NEGATIVE]
```

- 提示词用英文写，图像模型对英文的理解更稳定；中文是给人看的说明。
- **不要**加入任何游戏名、工作室名或在世画家的名字。
- 同一批图用同一个模型、同一套 STYLE 段；如果模型支持参考图，把**已经通过的第一张主视角图**作为风格参考一起传入。

---

## 0. 公共段落

### [STYLE] 画风（每张都要带）
```
Hand-drawn 2D game art in a European woodland-adventure comic style, like a panel from a classic animal storybook graphic novel. Heavy, hand-inked dark-brown pen lines with a slightly shaky, scratchy quality and strong variation in line weight, like a European adventure comic inked with a dip pen. Flat colour fills with one hard-edged shadow shape, plus dense ink hatching and cross-hatching in the shadows of objects. Objects are rich in inked detail: wood grain, cracks, splinters, nails, patches, stitches, chipped stones. Very dark, almost black-brown contact shadows under every object and along the base of the walls. No grain, no noise, no paper texture. Muted, desaturated, light palette: pale greyish-tan floorboards, soft brown walls, grey-violet snow, with small accents of teal blue, brick red and mustard yellow. Calm, even, neutral lighting with no strong coloured glow. Strong contrast in detail density: the open floor is sparse and calm, while furniture and clutter are piled densely along the walls and in the corners. Cozy, quiet, slightly lonely northern European woodland fairy-tale mood.
```

### [CHAR_STYLE] 角色画风（所有角色图都要带，接在 [STYLE] 后面）
```
Character art in a European comic and storybook style: confident dark-brown ink outlines with varied line weight and slightly broken strokes, short ink strokes along fur edges, dense ink hatching in the shadows, flat colour fills with one hard-edged shadow shape, matching the environment art, no grain or noise, in muted earthy tones with accents of brick red, mustard yellow, teal blue and olive green. Not watercolour. Naturalistic animal anatomy with gentle anthropomorphism: upright, grounded, with believable weight. Heavy hand-made winter clothing with visible patches, seams, knitted stitches, leather straps and wooden buttons. Calm, understated, believable facial expressions. Every character must share exactly the same line weight, hatching, colouring method and palette, as if drawn by one artist.
```

### [TECH] 技术段（按用途选）
- 场景：`16:9, 3840x2160, clean edges, no text.`
- 透明素材：`isolated on a fully transparent background, PNG with alpha, no ground, no frame, no text.`
- 图标：`single game item icon, centered, object fills 75% of the canvas, thick outline for readability at small size, soft small oval shadow beneath, 512x512, transparent background.`

### [NEGATIVE] 负面词
```
photorealistic, 3D render, CGI, glossy plastic, airbrushed shading on objects, soft watercolour washes, bloom, lens flare, neon, oversaturated, saturated orange, orange colour cast, glowing, dramatic lighting, film grain, noise, grain texture, paper texture, uniform sticker outline, highly detailed, intricate details, cluttered, busy, crowded, symmetrical layout, catalogue arrangement, ceiling, roof beams, snow on the indoor floor, anime, manga big sparkly eyes, chibi, kawaii, blush stickers, smooth plush toy look, vector flat design, clean vector cartoon, TV cartoon style, smooth uniform lines, clip art, empty stage, symmetrical box room, modern UI, isometric 45-degree corner view, fisheye, text, letters, captions, watermark, logo, signature, frame border, extra limbs, deformed hands, blurry, noisy, pure black, pure white
```

---

## 1. 场景

### A. 主视角房间：分块生成
整间屋一次生成会变成满屋杂物（第一批样张的问题），所以分块：先出**空房间** `room_bg`，家具单独出透明 PNG，在 Unity 里摆。

**A1 空房间 `room_bg.png`**
> 房间现在比一屏大（`ART_BIBLE.md` 5.1），空房间要分段出（`docs/tasks/T15-art.md` 第 2 条）：下面的提示词用来定画法，每段把画幅、“占画面百分比”和包含的部件改成那一段的。
```
[STYLE]
Top-down cutaway view of a small, almost empty one-room log cabin at night, seen from a high three-quarter angle of about 30 to 35 degrees, camera facing the back wall straight on (not a corner view), very weak perspective. The wooden floor fills about 60 to 65 percent of the picture: one large, clean, pale greyish-tan area of wide floorboards, with only the board seams and a few knots drawn. The walls are cut off very low: the back wall takes about the top quarter of the picture and the side walls are narrow bands along the left and right edges, their cut tops shown as log ends with a layer of snow on them. No ceiling, no roof beams. The front wall is removed, leaving a low wall of log ends and rough planks along the bottom edge, about 8 percent of the picture height, with snow on top. The wall bands may curve slightly and vary in height, enclosing the room in a natural, slightly irregular ring rather than a rigid box. Grey-violet snow and dark night visible beyond the walls in the four corners.
The walls are thick, old and crooked, uneven in height, with cracks, patched planks and wooden props, built from rough logs and planks full of inked grain; the room outline is irregular and not symmetrical. A very dark ink shadow band runs along the base of every wall.
Only these built-in parts: a snow-jammed plank door in the left wall band; a small square window in the back wall band left of centre, with snow on the sill; a fieldstone fireplace in the back wall band right of centre, projecting forward onto the floor, with an arched opening, a small fire and the chimney rising out past the cut top of the wall. The floorboards have only seams, a few scratches and a few scattered twigs.
Even, neutral, soft light, slightly brighter in the middle and slightly darker near the walls. No characters, no furniture.
16:9, 3840x2160, clean edges, no text.
```

**A2 家具（每件一张，透明 PNG）**：`room_fg_table`（小木桌，上面一本摊开的账本、两个陶杯、一盏马灯）、`room_fg_stools`（两只木凳，其中一只上睡着一只白猫）、`room_fg_bed`（简单木床，厚被子、旧枕头）、`room_prop_woodpile`（圆木柴堆）、`room_prop_teatree`（红陶盆小茶树）、`room_prop_rug`（门前旧地毯，椭圆）、`room_prop_hooks`（墙上汤勺和小铲子）、`room_prop_board`（挂小名牌的木牌）、`room_prop_thermometer`。
```
[STYLE]
{物件描述}, seen from the same high three-quarter angle of about 30 to 35 degrees as the room, facing straight on, so the top surface is clearly visible from above (not a front or side view). Clear silhouette with dense inked detail (wood grain, cracks, nails, stitches) and dense hatching in the shadows; a very dark contact shadow directly underneath. Group it with a few small clutter items (a basket, a crate, a sack, a jar) where it makes sense.
isolated on a fully transparent background, PNG with alpha, no ground, no frame, no text.
```
> 传参考图：把通过的 `room_bg` 一起传入，保证角度和颜色一致。

### B. 窗口第一视角 `view_window_bg.png` + `view_window_frame.png`
```
[STYLE]
First-person view looking out of a small cabin window at eye level, horizon at 45% of the image height. A thick dark wooden window frame fills the edges of the picture (top 12%, sides 10%, sill 18%), with old nails, a patched plank, frost flowers in the glass corners and a layer of snow on the sill. An old iron latch and a brass handle under the window. Outside: a snowy slope in the foreground, a layered pine forest in the middle distance, faint mountains far away, quiet falling snow, cool grey-violet and blue tones, deep blue dusk sky. A few leaves of a potted tea tree peek in at the bottom left corner. At the very bottom edge, the player's knitted mittens and thick sleeves resting on the sill, lit warmly from behind. The middle of the snowy area is empty, leaving room for visitors to stand.
16:9, 3840x2160, no text.
```
> 窗框和窗外要分成两层：`frame` 是窗框加手套（透明 PNG），`bg` 是窗外风景，客人夹在两层中间。

### C. 壁炉第一视角 `view_fireplace_{out|mid|high}.png`
```
[STYLE]
First-person crouching view in front of a rustic fieldstone fireplace, camera slightly above the opening and tilted down about 10 degrees. Arched fire opening left of centre taking 40% of the image width, logs and red embers inside, a black iron kettle on the stone mantel with a clay teapot beside it, a stack of round split logs with visible tree rings on the right, the corner of a bed with a wool blanket on the left, a wall thermometer and hanging ladles on the wall, an iron grill and fire tongs at the bottom. At the very bottom edge, the player's mittens reaching toward the warmth, their edges lit by the fire.
{FIRE_STATE}
16:9, 3840x2160, no text.
```
`{FIRE_STATE}` 分别替换成：
- `out`：`The fire is out: only a few dull embers and grey ash, the whole scene cold and blue-grey, very dim.`
- `mid`：`A steady medium fire, warm orange light on the stones, balanced warm and cool tones.`
- `high`：`A roaring fire, the whole scene bathed in bright orange light, long warm highlights on stone and iron.`

> 火焰本身最好另外做逐帧动画层（`fx_fire_*`）叠在炉口上，三张背景只负责环境光。

---

## 2. 角色

### 玩家猫：设定图 `player_cat_sheet`（先出这张）
**参考图**：传入 `docs/art/characters/guest_redfox_sheet.jpg` 和 `guest_bear_sheet.jpg`，作为**版式和画风**参考（不是造型参考）。
```
[STYLE] [CHAR_STYLE]
Character turnaround sheet of the player character: a young grey-brown tabby cat with darker stripes and amber eyes with vertical pupils, a rust-red knitted hat with two holes for its pointed ears, a long mustard-yellow knitted scarf, a patched olive-green wool coat, knitted mittens, worn leather boots, its striped tail showing below the coat. Stocky build, head-to-body ratio about 1:2.5, curious and quietly determined.
This character is only ever seen small, from a high top-down angle, so the design must read clearly as a silhouette: the rust-red hat, the mustard scarf and the striped tail are the key identifiers; the face is very simple, just two amber eyes and a small nose, no facial expressions needed.
Layout: on the left, three full-body views (front, side, back) standing in light snow; on the right, three small full-body action poses: shaking a small tree with both paws, carrying two firewood logs, lying curled up asleep on a quilt. Warm cream paper background with a soft grey wash, same layout as the reference sheets. 16:9, 2688x1512, no text, no watermark.
```

### 玩家猫：主视角精灵 `player_cat_*`
**参考图**：已通过的 `player_cat_sheet.jpg`（造型）+ 风格锚点。
```
[STYLE] [CHAR_STYLE]
The same tabby cat from the reference sheet, identical outfit and colours, full body, {DIRECTION}, {POSE}, seen from a three-quarter top-down angle of about 30 to 35 degrees, matching the cutaway room, small readable silhouette.
Character sprite, isolated on a fully transparent background, PNG with alpha, 256x256 per frame, feet at bottom centre.
```
- `{DIRECTION}`：`facing the camera` / `facing away from the camera` / `facing right in profile`
- `{POSE}`（帧数和方向见 `ART_BIBLE.md` 6.4 的动画表）：
  - 待机 `standing idle, breathing, tail gently curling, frame N of 4`
  - 走路 `walking cycle frame N of 6, {contact / down / passing / up} pose`
  - 摇树 `gripping a small tree trunk with both paws and shaking it, frame N of 4`
  - 交互 `reaching forward with one mittened paw, frame N of 3`
  - 睡觉 `lying down and curling up to sleep, frame N of 3`
- 不需要表情：脸保持两点眼睛和小鼻子，所有帧一致。

### 十五位客人
**参考图（必须传，如果模型支持）**：该角色的设定图 `docs/art/characters/guest_<名字>_sheet.jpg`（造型）+ 两张风格锚点：已通过的 `player_cat_sheet.jpg` 和 `guest_redfox.png`（画风）。造型、服装、配色、比例以设定图为准，下面的文字只是补充。

```
[STYLE] [CHAR_STYLE]
{CHARACTER}. Keep the exact design, outfit, colours and body proportions of the reference character sheet. Upright anthropomorphic animal in hand-made, patched European folk winter clothing, muted colours, a few snowflakes on the fur and clothes, a faint puff of white breath.
Waist-up portrait, three-quarter view facing the centre, standing outdoors in snow as seen through a window, character fills 85% of the canvas height, isolated on a fully transparent background, PNG with alpha, 1024x1024.
```

| 文件 | 体型 | `{CHARACTER}` |
|---|---|---|
| guest_rabbit | 敦实 | A cream-white rabbit with long ears, a checked headscarf, a knitted rust-red scarf, a sage-green blouse, a rust-red pinafore dress with a white apron; small dark eyes, gentle and shy |
| guest_tit | 圆球 | A round black-and-white tit bird in a rust-orange knitted bobble hat, an olive-grey wool coat, a leather satchel with a small brass flask, sometimes holding a folded letter |
| guest_squirrel | 圆球 | A dark brown fluffy squirrel with big glowing yellow eyes, a bushy tail, a dark red scarf and a short olive-green cape with a wooden toggle |
| guest_hedgehog | 圆球 | A round dark-brown hedgehog with snow on its spines, a warm tan face, small yellow eyes, a very long rust-red knitted scarf trailing to the ground |
| guest_deer | 修长 | A slender light-brown young deer with small branching antlers, a brown wool jacket with a scarf, short trousers, carrying a bundle of firewood and twigs; small dark eyes |
| guest_marten | 敦实 | A white marten with glowing yellow eyes, a long olive-grey coat with rust-red cuffs and patches, a grey knitted scarf, paws held together |
| guest_goat | 修长 | An old white goat with curled horns and round wire spectacles, a long brown wool dress and shawl, a wicker basket of yarn, knitting needles in hand |
| guest_redfox | 修长 | A rose-pink fox with glowing yellow eyes and a fluffy pink tail, a long dark brown apron with crossed straps at the back, holding a small cup |
| guest_raccoon | 修长 | A grey raccoon with a black eye mask and ringed tail, a soft grey bucket hat, a long leather work apron, a blanket roll on its back, carrying a small tin pail |
| guest_owl | 圆球 | A round speckled brown-and-cream owl with huge glowing yellow eyes, a dark red scarf, holding a small oil lantern |
| guest_bear | 敦实 | A sturdy brown bear in a soft grey bucket hat, tan work dungarees, a blanket roll on its back, carrying a big log on its shoulder; small dark eyes |
| guest_crow | 修长 | A black crow with glowing yellow eyes, a tall crooked pointed hat, a ragged grey-green patched cloak, a faint white breath |
| guest_skunk | 修长 | A black-and-white skunk with a badger-like striped face and glowing yellow eyes, a dark soft bucket hat, a dark wool jacket, olive trousers, a canvas backpack |
| guest_wolf | 修长 | A tall grey wolf with calm eyes, a grey felt hat, a long dark navy coat, a grey-blue scarf, holding a lit oil lantern |
| guest_whitefox | 圆球 | A small snow-white fox with amber eyes and a fluffy white tail, a large floppy brown pointed hat, a rust-red scarf, a dark grey short cape and a small cross-body satchel |

## 3. 物品图标（统一模板）
```
[STYLE]
{ITEM}, seen from above at about 30 degrees.
Single game item icon, centered, object fills 75% of the canvas, thick outline for readability at small size, at most three or four interior details, soft small oval shadow beneath, 512x512, transparent background.
```

| 文件 | `{ITEM}` |
|---|---|
| item_wood | Two short split firewood logs with bark and visible tree rings |
| item_charcoal | A small pile of black charcoal chunks with faint red glow in the cracks |
| item_fruit | Two small red wild apples with a leaf |
| item_nut | A handful of hazelnuts and acorns |
| item_mushroom | Two brown forest mushrooms with a bit of moss |
| item_tea | A small bundle of dried green tea leaves tied with twine |
| item_fish | A silver river fish on a sprig of pine |
| item_meat | A slab of cured meat on the bone wrapped in brown paper and string |
| item_crystal | A glowing six-pointed ice crystal snowflake coin, pale blue |
| special_lampoil | A small dented tin oil lamp with a warm glowing flame |
| special_warmstone | A smooth dark river stone with a soft warm amber glow inside |
| special_kindling | A tight bundle of thin dry twigs tied with rope |
| special_driedfruit | A small cloth sack of frozen dried berries, frost on the opening |
| special_windchime | A wind chime of a twig with hanging pine cones, leaves and a small wooden tag |
| special_fruitsapling | A small fruit sapling in a burlap root ball with two tiny red fruits |
| special_woodsapling | A small bare sapling in a burlap root ball, sturdy and woody |
| special_scarf | A rolled hand-knitted wool scarf in brick red with a fringe |
| special_premiumtea | A small dark wooden tea box with the lid open, neat packets of tea inside |

---

## 4. UI
```
[STYLE]
Hand-drawn game UI asset: {UI_ITEM}. Flat front view, no perspective, clean silhouette, isolated on a transparent background, no text.
```

| 文件 | `{UI_ITEM}` |
|---|---|
| ui_panel_parchment | A large rectangular sheet of aged parchment with torn, slightly scorched edges, pinned by brass tacks at the corners, plain empty centre, designed for 9-slice scaling |
| ui_banner | A horizontal cloth ribbon banner with folded ends and small pine sprigs, empty in the middle for a title |
| ui_button_wood | A small rectangular wooden plaque button with ink outline and two tiny nails, a little snow on the top edge, empty centre |
| ui_slot | A square wooden inventory slot frame with a recessed centre and a little snow on the top edge |
| ui_bodytemp | A vertical glass thermometer tube in a wooden mount with red liquid, frost creeping on the lower part |
| ui_sundial | A round wooden sundial plate divided into 8 segments |
| ui_heart | A small hand-drawn red heart icon and an empty outline version |
