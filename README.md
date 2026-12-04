# BASEBALL PRISON（プロトタイプ）

> 野球がしたかった。ただ、それだけだった。

2011年ごろの高校野球部を舞台にした「理不尽追体験型アドベンチャー」のプロトタイプです。
一人称視点で、理不尽な野球部の日常をイベント＋ミニゲームとして体験します。

- ゲームの企画・コンセプトは kosuke の友人のもので、このリポジトリはそのプロトタイプ実装です。仕様を変えるときは企画者に確認してください。
- 登場人物の名前・セリフはすべて仮（プレースホルダ）です。実在の人物名は入れないでください。
- 設定上のルール：1年生の面倒を見る（指導・制裁する）のは基本的に **2年生**。3年生は1年生に直接関わりません。NPCのセリフもこれに合わせてください。

プレイテスト版: https://baseball-prison.pages.dev/

---

## 1. 現在の内容（朝7時の「声出し練習」）

1. **自由行動（6:55）** グラウンドを歩き回り、NPCに近づくと頭上に ▼ が出る。クリックで会話（クリックごとに次の行）。
   - 先輩に2回目に話しかける、ベンチに座る、などをすると制裁カットシーン。1回目は警告で操作が戻り、繰り返すとゲームオーバー。
2. 一定時間（`freeRoamSeconds`、既定60秒）経つと **「1年！！」** の号令 → 1年生がクラスごとに4列で整列して座る。
3. 先輩（キャプテン）がルール説明。
4. **声出し練習** 1年生が1人ずつライトのファウルポールまで走り、「押忍！！」「おはようございます！！」「こんにちは！！」「こんばんは！！」「失礼します！！」の5つを叫ぶ。
   - **他の1年の番（ランダムに2人）**：声が大きければすぐ Space かクリックで「押忍！！」と返事、小さければ黙る。手がかりは文字の大きさだけ。
   - **自分の番**：ゴルフゲーム風のメーターを緑の範囲で止める。5つ全部に返事が来るまでやり直し。後のフレーズほど針が速く、緑が狭くなる。
5. **先輩の怒りメーター** 間違った返事・自分の番の失敗や遅れで溜まり、満タンで腹パンのカットシーン → GAME OVER。大きい声を無視し続けても即ゲームオーバー。
6. クリアすると、列に戻ったあと結局1発殴られて GAME CLEAR。

### 操作

| 操作 | キー |
|---|---|
| 移動 / 走る | WASD・矢印キー / 左Shift |
| 視点 | マウス（クリックでマウスロック） |
| 会話・座る・返事・メーター停止 | 左クリック / Space（E・Enter も可の場面あり） |
| メニュー（再開・音量・タイトルへ） | Esc |
| 自由行動をスキップ（デバッグ用） | T |
| 終了画面からリスタート | R |

### サウンド方針

BGMなし。環境音＋効果音のみ。音声は声出しの掛け声だけ（合成音声。「押忍」は「オス」と読ませる）。先輩のセリフは文字のみ。

---

## 2. 技術スタック

| 項目 | 内容 |
|---|---|
| エンジン | Unity **6.6（6000.6.4f1）**（`ProjectSettings/ProjectVersion.txt`）。非LTSなので6.7 LTSが出たら移行を検討 |
| 描画 | URP 17.6 |
| ターゲット | **Web（WebGL2）**。ブラウザで見せやすいため |
| 入力 | Input System 1.20（`Keyboard.current` / `Mouse.current` を直接読む） |
| UI | IMGUI（`OnGUI`）。日本語は同梱の Noto Sans JP サブセット（WebGLはOSフォントに頼れないため） |
| プレイヤー | 自前の一人称コントローラ（CharacterController）。Starter Assetsは不使用 |
| 見た目 | PS2時代のGTA風：ローポリ、256〜512pxテクスチャ、フォグ、半分解像度で描画してポイント補間で拡大、MSAAなし |
| バージョン管理 | Git + **Git LFS**（画像・音声・フォント・FBXなど。`.gitattributes` 参照）。Unity側は Force Text |

開発中は Claude が [MCP for Unity（CoplayDev）](https://github.com/CoplayDev/unity-mcp) 経由でUnityエディタを操作していました（このプロジェクトのみに導入）。人が普通にUnityで開いて作業しても問題ありません。

---

## 3. セットアップ

1. Unity Hub で **6000.6.4f1** と **Web Build Support** モジュールを入れる。
2. Git LFS を入れてから clone する（入れずに clone すると画像・音声がポインタファイルのままになる）。
   ```
   git lfs install
   git clone https://github.com/shibata21/baseball-prison.git
   ```
3. Unity Hub でフォルダを開く。初回は `Library/` の生成に時間がかかる。
4. `Assets/Scenes/Ground.unity` を開いて再生。ビルド対象シーンはこれ1つだけ（`SampleScene.unity` はテンプレートの残り）。

元の作業フォルダ（kosuke のPC）: `C:\Users\kosuk\dev\baseball-prison`

---

## 4. フォルダ構成と主なファイル

```
Assets/
  Scripts/              ゲーム本体（ランタイム）
  Editor/               シーン生成・見た目・ビルド用のエディタ拡張
  Scenes/Ground.unity   本番シーン（SceneBuilder が生成）
  Materials/ Models/ Textures/   生成された素材
  Resources/Audio/      効果音・環境音・掛け声（gen_audio.py が生成）
  Resources/NotoSansJP.ttf      日本語フォント（サブセット）
  Shaders/GradientSky.shader    空のグラデーション
Tools/                  素材生成スクリプト（Python / PowerShell）と元素材
```

### ランタイム（`Assets/Scripts/`）

| ファイル | 役割 |
|---|---|
| `GameDirector.cs` | ゲーム進行の中心。フェーズ（FreeRoam → Gather → Explain → Drill → End / Cutscene / GameOver）、ルール説明、声出し、メーター、怒り、カットシーン、HUD をすべて持つ。調整用の値は冒頭の public フィールド（下表） |
| `GameMenu.cs` | タイトル画面と Esc メニュー（再開・音量・タイトルへ）。ブラウザでは Esc でマウスロックが外れるので、ロック解除でもメニューを開く |
| `PlayerInteraction.cs` | ▼マーカー表示、クリックでの会話送り、ベンチに座る。制裁イベントは GameDirector に渡す |
| `NpcDialogue.cs` | 自由行動中のNPCの会話テキスト。並び順は GameDirector の `freshmen` / `senpais` と対応（仮名：青木, 井上, 上田, …） |
| `Npc.cs` / `NpcLimbs.cs` | NPCの移動・着座 / 手足の振り（見た目のみ） |
| `FirstPersonController.cs` | 一人称移動と視点 |
| `GameAudio.cs` | 全サウンド。自分自身を生成し、GameDirector が静的メソッドを呼ぶ。マスター音量は `AudioListener.volume` |
| `GameText.cs` | IMGUI用の文字描画ヘルパー（文字サイズは画面高さ比） |

GameMenu や NPC の会話は**実行時に追加**しています。複数人（複数のClaudeスレッド）が同じシーンファイルを触って衝突しないようにするためです。

### 主な調整値（`GameDirector` の Inspector / フィールド）

| フィールド | 既定 | 意味 |
|---|---|---|
| `freeRoamSeconds` | 60 | 「1年！！」までの自由行動時間 |
| `judgeTurns` | 2 | 自分の番の前に判定する他の1年の人数 |
| `angerMax` | 4 | 怒りメーターの最大値 |
| `meterLapLimit` | 5 | 自分の番で、針がこの回数往復しても叫ばないと怒られる |
| `replySeconds` | 0.65 | 他人の番で返事できる猶予（秒） |
| `ignoreLimit` | 4 | 大きい声を無視した回数の合計がこれで即ゲームオーバー（非表示カウント） |
| `columns` / `rows` / `playerSeat` | 4 / 3 / 4 | 整列の列数・行数・プレイヤーの席 |
| `polePosition` / `shoutSpot` | — | ライトポールと叫ぶ位置 |

ルール説明のセリフは `RuleTalk`、掛け声は `Phrases`（どちらも GameDirector.cs）。

### エディタ拡張（`Assets/Editor/`、メニュー **BaseballPrison**）

| メニュー / ファイル | 内容 |
|---|---|
| `Rebuild Scene`（`SceneBuilder.cs`） | `Ground.unity` を**プリミティブからまるごと作り直す**。グラウンド、校舎、フェンス、ベンチ、NPC 配置など。手でシーンを編集しても再生成で消えるので、恒久的な変更は SceneBuilder 側に書く |
| `Apply Retro Settings` | 描画スケール0.5・ポイント補間・MSAAなし、Webビルド設定（圧縮なし、ストリッピングHigh、サイズ優先） |
| `Build Web` | `Builds/Web` に Web ビルド |
| `Render Character Preview`（`CharacterArt.cs`） | キャラの見た目確認用 |
| `CharacterArt.cs` | キャラクターのローポリ体・手足・顔を生成（テクスチャは256x128のアトラス1枚） |
| `EnvironmentArt.cs` | 地面・フェンス・校舎・木のテクスチャ割り当てと朝もや。BuildScene の最後で実行 |
| `AudioImport.cs` | 音声のインポート設定（モノラル、Vorbis） |
| `WebBuildPatch.cs` | ビルド後の `index.html` に「マウスロック拒否で落ちる」対策を挿入。ビルドファイル名をハッシュ化（デプロイ直後にキャッシュの新旧が混ざって落ちるのを防ぐ） |

バッチモードで全部（設定→シーン生成→ビルド）を回すとき:

```
Unity.exe -batchmode -quit -projectPath <プロジェクト> -executeMethod SceneBuilder.BuildAll
```

---

## 5. 素材の作り直し（`Tools/`）

素材はすべてスクリプトで生成しているので、ライセンス管理が必要な外部素材はフォント（Noto Sans JP, OFL）だけです。

| やりたいこと | コマンド | 出力 |
|---|---|---|
| ワールドのテクスチャ | `py Tools/gen_world_textures.py`（要 Pillow） | `Assets/Textures/World/` |
| キャラのテクスチャ | `py Tools/gen_character_textures.py`（要 Pillow） | `Assets/Textures/Characters/` |
| 掛け声の元音声（セリフを変えたときだけ） | `powershell -File Tools/tts_voices.ps1`（Windows の Microsoft Ichiro 音声） | `Tools/VoiceSource/` |
| 効果音・環境音・掛け声の加工 | `py Tools/gen_audio.py`（標準ライブラリのみ） | `Assets/Resources/Audio/` |
| 日本語フォントのサブセット | `uv run --with fonttools Tools/subset_font.py` | `Assets/Resources/NotoSansJP.ttf` |

**注意**: フォントは「JIS第1水準漢字＋C#ソース中に出てくる文字」だけを残しています。新しいセリフで第2水準の漢字などを使ったら、`subset_font.py` を再実行しないとWeb版で文字が表示されません。

---

## 6. ビルドとデプロイ

1. `BaseballPrison > Build Web`（または上の BuildAll）→ `Builds/Web/` に出力（git 管理外）。
2. プレイテスト用は **Cloudflare Pages**（プロジェクト名 `baseball-prison`）:
   ```
   npx wrangler pages deploy Builds/Web --project-name baseball-prison
   ```
   - 本番: https://baseball-prison.pages.dev/
   - 確認用ブランチ: `--branch rules-test` / `visuals-test` / `audio-test` を付けると `https://<ブランチ名>.baseball-prison.pages.dev` に出る
3. 一般公開先は **unityroom** の予定。アップロードは kosuke 本人のブラウザログインが必要。アップロード前に unityroom の最新の圧縮設定の案内を確認すること（現在のビルドは圧縮なし）。

`Builds/Web` は1つしかないので、複数人が並行してビルドすると上書きし合います。デプロイ前にタイムスタンプを確認してください。

旧 GitHub Pages 版（`shibata21/baseball-prison-web`）は使っていません。

---

## 7. 開発上の注意

- **Unity 6.6 はドメインリロードが既定でオフ**。static 変数は再生開始時に明示的にリセットすること。
- シーンは SceneBuilder の生成物。見た目・配置の変更は `SceneBuilder.cs` / `CharacterArt.cs` / `EnvironmentArt.cs` に書く。
- これまでの作業分担（ファイルの衝突を避けるため）: 見た目＝`Assets/Editor/` の Art 系と SceneBuilder、ルール＝`Assets/Scripts/` のゲーム進行系、音＝`GameAudio.cs` と `Assets/Resources/Audio/`。
- WebGL では Esc でマウスロックが外れる、ロック要求が拒否されることがある、といったブラウザ特有の挙動に注意（GameMenu と WebBuildPatch で対処済み）。
- 企画書にあった「初日の部則30項目以上の書き取り」はこのプロトタイプには入れていません。

## 8. 今後の予定・アイデア（企画より）

- 3年間を通した分岐シナリオ。テーマは暴力・服従・集団心理・理不尽の連鎖。サブ要素に野球、成績、恋愛。
- 声出し以外のイベント（例: 先輩の服を買わされる「先輩オークション」、パシリ、ノック練習など）。所持金や体力を次のイベントに持ち越す案あり。
