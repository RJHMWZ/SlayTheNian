# 《爆竹驱年》音频制作与验收

## 声音来源

沿用工程中的五首配乐和 Victory.mp3、Defeat.mp3。工程内未找到这七个原文件的授权记录，发行前应与原作者或采购记录核对。此次新增的 36 个 WAV 全部由 FestivalSoundSynth 离线合成，使用受控噪声、衰减振子和打击乐模型，无外部采样。

| 原文件（相对 Assets/Sleigh/Audio） | 场景 | 源文件综合响度 |
| --- | --- | --- |
| BGM/MainMenu.mp3 | 主菜单 | −13.8 LUFS |
| BGM/Exploration.wav | 地图、商店、探索 | −19.1 LUFS |
| BGM/NormalBattle.wav | 普通战、精英战 | −13.4 LUFS |
| BGM/BossBattle.wav | 年兽战 | −12.6 LUFS |
| BGM/Ending.wav | 结局 | −15.0 LUFS |
| SFX/Victory.mp3 | 战斗胜利 | −17.1 LUFS |
| SFX/Defeat.mp3 | 战斗失败 | −15.8 LUFS |

在 Unity 菜单选择 `Sleigh/Bake Festival Audio` 可重新合成整套音效。该命令会重写 Generated 下的合成文件并更新版本 4 的 AudioBank。手工录制素材应另存，避免被重建覆盖。生成格式为 48 kHz、16 位、单声道 PCM。五首长曲压缩驻留，短音效预载。

## 触发规则

| 画面节点 | 声音与层次 |
| --- | --- |
| 悬停、拾取 | cardHover 按手牌位置走五声音阶，pick 对应选中或拖起 |
| 抽取和回收 | draw 对应起飞，seat 对应落手。弃置用 discard，消耗用 burn，洗牌只在开始时播放一次 shuffle |
| 出牌 | grab 对应飞向施放区，play 对应插图激活。按出牌快照判断是否同时播放 spend，免费牌略过。获得喜气用 energy |
| 命中 | 挥出时用 whoosh，接触时用 hit 或玩家专属 hurt。重击叠加 crit，斩击与穿刺叠加 edge，闪电用 spark |
| 护盾 | block 对应成盾，blockHit 对应抵挡。护甲归零时叠加 shatter，只有损失生命才叠加受伤声 |
| 回复、状态 | heal 用五声上行，buff 用短拨弦，debuff 用低锣和木击 |
| 敌人和年兽 | 普通敌人消散用 death。年兽由 bossRise 起势，落地用 bossLand，变身用 transform，终击消散用 bossFall |
| 胜利和奖励 | 胜利彩纸出现时播放 win，压岁钱和遗物入账分别用 coin、relic。稀有年礼淡入至 45% 时响一次 rare，关闭或复用的卡面不再触发 |

## 混音与检查

- 四路配乐通道交叉淡化。按曲目校正响度，在重击、破盾、年兽登场和奖励期间短暂降低配乐。自动衰减与玩家保存的音量独立。
- 预建音源中最多同时使用 10 路音效。细节、卡牌、战斗、辅助提示和重要提示共享总额，各自上限为 2、4、6、3、2。优先保留关键提示和接触瞬间。随机选取的多样本提示避开上一次选取，固定音阶与力度档位保留原顺序。
- 校验日志中的 `AUDIO_BANK_PASS` 检查资源、预载和多样本绑定。`AUDIO_VOICES_PASS` 检查音源优先级、静音、滑杆调整及随机流隔离。
- 实录从 Unity 监听器的压缩器之后取样。默认设置为总音量 80%、配乐 45%、音效 80%。本轮 45.25 秒测试片段综合响度为 −25.5 LUFS，真峰值 −5.6 dBTP。片段覆盖开场、地图、精英战、领奖和年兽战。指标仅对应这次测试对局。
