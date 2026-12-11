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
Hand-drawn 2D game art in a European woodland-adventure comic style, like a page from a classic animal storybook graphic novel. Bold, confident dark-brown ink outlines with varied line weight and slightly broken strokes, thinner interior lines, ink hatching in the shadow areas of wood, fur and cloth. Flat colour fills with visible brush texture and a single hand-drawn shadow tone, like hand-inked cel shading, plus subtle paper grain. Moderately saturated, warm earthy palette: orange-brown wooden floorboards, honey and chestnut wood, teal-blue and brick-red fabrics, mustard yellow, moss green, grey-violet snow, deep indigo shadows; the orange firelight is the brightest colour. Soft radial pools of warm fire and lantern light on the floor, fading quickly into cool, dim, blue-violet corners. Cozy, quiet, handmade, slightly lonely mood of a northern European woodland fairy tale. Rustic, worn, patched, imperfect objects.
```

### [CHAR_STYLE] 角色画风（所有角色图都要带，接在 [STYLE] 后面）
```
Character art in a European comic and storybook style: confident dark-brown ink outlines with varied line weight and slightly broken strokes, short ink strokes along fur edges, fine ink hatching for fur direction and shadows, flat colour fills with visible brush texture and one hand-drawn shadow tone, matching the environment art, in earthy tones with accents of brick red, mustard yellow, teal blue and olive green. Not watercolour. Naturalistic animal anatomy with gentle anthropomorphism: upright, grounded, with believable weight. Heavy hand-made winter clothing with visible patches, seams, knitted stitches, leather straps and wooden buttons. Calm, understated, believable facial expressions. Every character must share exactly the same line weight, hatching, colouring method and paper texture, as if drawn by one artist.
```

### [TECH] 技术段（按用途选）
- 场景：`16:9, 3840x2160, clean edges, no text.`
- 透明素材：`isolated on a fully transparent background, PNG with alpha, no ground, no frame, no text.`
- 图标：`single game item icon, centered, object fills 75% of the canvas, thick outline for readability at small size, soft small oval shadow beneath, 512x512, transparent background.`

### [NEGATIVE] 负面词
```
photorealistic, 3D render, CGI, glossy plastic, airbrushed shading on objects, soft watercolour washes, bloom, lens flare, neon, oversaturated, anime, manga big sparkly eyes, chibi, kawaii, blush stickers, smooth plush toy look, vector flat design, modern UI, isometric 45-degree corner view, fisheye, text, letters, captions, watermark, logo, signature, frame border, extra limbs, deformed hands, blurry, noisy, pure black, pure white
```

---

## 1. 场景

### A. 主视角房间 `room_bg.png`
```
[STYLE]
Interior of a tiny one-room log cabin on a snowed-in mountain pass at night, shown as a cutaway diorama seen from a three-quarter top-down angle of about 30 to 35 degrees, so that a round rug on the floor appears as an ellipse about twice as wide as it is tall; camera facing the back wall straight on (not a corner view), very weak perspective. The front wall is removed, leaving only a low strip of log ends along the bottom edge. Back wall and both side walls visible, one or two roof beams at the top, snow and dark night around the outside edges of the cabin.
Layout: on the LEFT wall a plank door half-buried by snow pushed through its cracks, a small wooden notice board with little hanging name tags beside it, a worn rug in front of the door. On the BACK wall left of centre a small square window showing a snowy slope and pine trees under a deep blue night sky, snow piled on the sill; next to it a small tea tree in a red clay pot. On the BACK wall right of centre a rustic fieldstone fireplace with an arched opening and a glowing fire, a black iron kettle on the mantel, a chimney rising to the ceiling, a stack of round split logs beside it, a wall thermometer, ladles and a small shovel hanging on the RIGHT wall. Bottom right: a simple wooden bed with a thick quilt and an old pillow. Bottom centre-left: a small wooden table with an open ledger, clay cups and a lit oil lantern, two wooden stools, a white cat asleep on one stool.
Lighting: a large warm oval pool of firelight on the floorboards in front of the fireplace and a small warm pool under the lantern; everything else cool, dim and blue-violet. Empty floor space in the middle for a character to walk. No characters.
16:9, 3840x2160, clean edges, no text.
```
> 出完以后，桌子、凳子和猫、床、前景矮墙根要单独切成透明 PNG（见 ART_BIBLE 第 10 节）。如果模型支持局部重绘，可以直接让它单独再画一张同角度的透明素材。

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
