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
European storybook illustration in a hand-inked comic style. Bold, slightly wobbly dark-brown ink outlines with varied line weight, thin interior lines, loose cross-hatching only in the shadows. Mostly flat colour fills with one shadow tone, subtle paper grain. Muted, earthy winter palette: weathered honey and chestnut wood, brick red, mustard yellow, moss green, slate blue cloth, grey-violet snow, deep indigo shadows; the only saturated colour is the orange firelight. Warm pools of lantern and fire light on the floor fading quickly into cool, dim, blue-violet corners. Cozy, quiet, handmade, slightly lonely mood of a northern European woodland fairy tale. Rustic, worn, patched, imperfect objects.
```

### [TECH] 技术段（按用途选）
- 场景：`16:9, 3840x2160, clean edges, no text.`
- 透明素材：`isolated on a fully transparent background, PNG with alpha, no ground, no frame, no text.`
- 图标：`single game item icon, centered, object fills 75% of the canvas, thick outline for readability at small size, soft small oval shadow beneath, 512x512, transparent background.`

### [NEGATIVE] 负面词
```
photorealistic, 3D render, CGI, glossy plastic, airbrush gradients, bloom, lens flare, neon, oversaturated, anime, manga big sparkly eyes, chibi, kawaii, vector flat design, modern UI, isometric 45-degree corner view, fisheye, text, letters, captions, watermark, logo, signature, frame border, extra limbs, deformed hands, blurry, noisy, pure black, pure white
```

---

## 1. 场景

### A. 主视角房间 `room_bg.png`
```
[STYLE]
Interior of a tiny one-room log cabin on a snowed-in mountain pass at night, shown as a cutaway diorama seen from a high angle of about 50 degrees, camera facing the back wall straight on (not a corner view), very weak perspective. The front wall is removed, leaving only a low strip of log ends along the bottom edge. Back wall and both side walls visible, one or two roof beams at the top, snow and dark night around the outside edges of the cabin.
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

### 玩家 `player_*`
```
[STYLE]
A small anthropomorphic young mouse-like villager seen from behind, bundled in a thick knitted hat, long scarf, patched wool coat, mittens and old leather boots; the face is not visible. Stocky proportions, head-to-body ratio about 1:2.4. Seen from a high angle of about 50 degrees, matching a top-down cutaway room.
Character sprite, full body, {DIRECTION}, isolated on a fully transparent background, PNG with alpha, 256x256 per frame, feet at bottom centre.
```
> 玩家的物种在 GDD 里没写，这里先写成「小村民」。如果策划想要别的动物或人类，替换第一句即可。**不要做成和参考游戏主角一样的老鼠造型。**

### 十五位客人（统一模板）
```
[STYLE]
{CHARACTER}. Anthropomorphic animal villager, stocky and rounded, head-to-body ratio about 1:2.4, small simple dot-like eyes with a hint of amber, gentle expression, hand-made patched European folk winter clothing, a few snowflakes on the fur and clothes, a faint puff of white breath.
Waist-up portrait, three-quarter view facing the centre, standing outdoors in snow as seen through a window, character fills 85% of the canvas height, isolated on a fully transparent background, PNG with alpha, 1024x1024.
```

| 文件 | `{CHARACTER}` |
|---|---|
| guest_rabbit | A shy cream-white rabbit with one notched ear, a checked headscarf, a red scarf, a faded green apron with a patch at the hem, holding a small wicker basket |
| guest_tit | A round little tit bird in a brown knitted bobble hat and an olive-green felt coat, a leather satchel with a small brass spyglass sticking out, a folded letter in its beak |
| guest_squirrel | A dark chestnut and charcoal squirrel with a huge bushy tail and round amber eyes, a red scarf and a short cape, a small cloth bag with nuts spilling out |
| guest_hedgehog | A round shy hedgehog with snow caught in its spines, a red knitted scarf, tiny arms and legs, timid eyes |
| guest_deer | A light-brown young deer with short antlers hung with a tiny bell, a short brown jacket and scarf, a bundle of herbs and firewood on its back, cloth-wrapped hooves |
| guest_marten | An elegant white marten with yellow eyes and a grey-tipped tail, a long olive-green coat with red cuffs and a grey scarf |
| guest_goat | A white goat with curled horns and round wire spectacles, a chunky knitted scarf, a long grey-brown dress, a basket of wool and knitting needles |
| guest_redfox | A rose-red fox with yellow eyes and a fluffy tail, a dark apron with long ties, holding a steaming cup in both paws, a big trader's pack |
| guest_raccoon | A blue-grey raccoon with a black eye mask, a wide-brimmed hat, a leather apron, a bedroll on its back, carrying a small tin bucket, damp paws |
| guest_owl | A round-faced owl with brown-grey feathers, a dark brown scarf, yellow eyes, a small lantern hanging from one claw, old book pages tucked under a wing |
| guest_bear | A sturdy brown bear cub in a wide-brimmed hat and cream dungarees, a bedroll on its back, carrying a big round log on its shoulder |
| guest_crow | A black crow with blue-violet sheen on its feathers, a pointed old hat and a ragged cloak, yellow eyes, a red string tied around one claw |
| guest_skunk | A shy black-and-white skunk with a white face stripe, a small top hat, a long dark old coat and a worn shoulder bag, keeping a polite distance |
| guest_wolf | A quiet grey wolf with calm eyes and a low tail, a bowler hat, a long dark-blue coat and a grey-blue scarf, holding an oil lantern |
| guest_whitefox | A snow-white fox with a grey tail tip, a pointed hat, a dark grey cloak, a red scarf and a small cross-body bag, calm and aloof |

---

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
