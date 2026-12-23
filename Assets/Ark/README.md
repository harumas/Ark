# Ark

Unity 向けの汎用ゲーム開発基盤ライブラリです。プロジェクトをまたいで使い回せる、小さくテスト済みのプリミティブを集めています。

## インストール

対象プロジェクトの `Packages/manifest.json` の `dependencies` に追記してください。

```json
"com.harumas.ark": "https://github.com/harumas/Ark.git?path=Assets/Ark"
```

または Unity エディタの **Package Manager > `+` > Add package from git URL** から同じ URL を指定しても構いません。

### 要件

- Unity 6000.5 以降
- Input System (`com.unity.inputsystem`)
- uGUI (`com.unity.ugui`)

依存パッケージは `package.json` に明記済みなので、インストール時に自動で解決されます。

## 構成

| モジュール | 内容 |
|---|---|
| `Ark.Basis` | `Event` / `Timer` / `SingletonMonoBehaviour` / `Smoothing` など、他の全モジュールが土台にする最小限のプリミティブ |
| `Ark.Input` | Input System の `InputAction` を Guid ベースで扱うラッパーと、ゲームパッド振動の管理。エディタでのマウス負荷の軽減も含む |
| `Ark.Scenes` | フェード演出つきのシーン遷移 |
| `Ark.GUI` | 画面（Canvas）の開閉・重ね順・カーソル表示をまとめて管理するシングルトン |
| `Ark.GR` | プロジェクト内のシングルトンへの参照を1箇所に集約するクラス (Global Reference) |
| `Ark.Character` | 壁・段差・坂に対応した人型の移動 (`CharacterController` の代わり) |
| `Ark.Audio` | 立体音響の距離減衰、AudioSource の使い回し、続けて同じ音を鳴らさない抽選 |
| `Ark.Diagnostics` | 画面左上に FPS と CPU / GPU のフレーム時間、コミット番号とシーン名を表示するデバッグ表示 |
| `Ark.Mathematics` | Unity の型に依存しない、自作のベクトル・行列などの数学ライブラリ |

## 使い方

### Event — 安全に購読解除できるイベント

`event` と違い、購読の追加・解除で確保が発生しません。1人の購読者が例外を投げても他の購読者には伝わりません。

```csharp
using Ark;

private readonly Event<int> _OnDamaged = new();
public IReadOnlyEvent<int> OnDamaged => _OnDamaged;

_OnDamaged.Subscribe(damage => Debug.Log(damage)).AddTo(this); // GameObject破棄で自動解除
_OnDamaged.Execute(10);
```

### Timer — 確保を伴わない値型タイマー

```csharp
using Ark;

private Timer _Timer = new(3f, autoReset: true);

void Update()
{
    _Timer.Tick(Time.deltaTime);

    if (_Timer.IsOverLimit) Spawn();
}
```

### 補助関数

```csharp
using Ark;

_Speed = Smoothing.Approach(_Speed, target, 10f, Time.deltaTime); // フレームレートに左右されない Lerp
items.Shuffle(seed);                                              // 同じシードなら同じ並び
var seed = StableHash.Compute("Field_01");                        // 実行環境が変わっても同じ値
```
### Ark.Input — Guid ベースの入力

Project-wide Input Actions のアクション名をリネームしても壊れないよう、文字列ではなく Guid で引きます（`InputSystem/GenerateActionName` メニューで自動生成）。

```csharp
using Ark.Input;

var jump = InputProvider.CreateEvent(ActionGuid.Player.Jump);
jump.Performed.Subscribe(_ => Jump()).AddTo(this);
```

### Ark.Input — 再生中のマウス負荷を下げる（Windows エディタ）

高レポートレート（1000Hz など）のマウスで視点を振ると、エディタがマウスのメッセージ処理に追われて固まることがあります。メニューの **Ark > 再生中のマウス負荷を下げる** を有効にすると、再生中にカーソルがロックされている間だけ、原因になる従来型のマウスメッセージを止めます。マウスのレートは落ちません。

- 初期状態では無効です。設定は PC ごとに保存され、Ark を使う全てのプロジェクトで共有されます
- Esc などでロックを外す、一時停止する、他のウィンドウに移る、のいずれかで元に戻ります
- エディタ専用で、ビルドには含まれません

以下には対応していません。

- ホイール（ロック中は届きません）
- 旧 Input Manager（`Input.GetMouseButton` など）と `OnGUI` のマウスイベント
- Simulator ビュー
- ロック中にエディタのダイアログが割り込んだ場合、閉じるまでカーソルが見えないことがあります（Enter / Esc で閉じられます）

動作は Unity 6000.6.11f1 / Windows 11 で確認しています。

### Ark.Scenes — フェード付きシーン遷移

```csharp
using Ark.Scenes;

await SceneLoader.LoadAsync("Battle");
```

### Ark.GUI / Ark.GR — 画面管理

```csharp
using Ark;
using Ark.GUI;

GR.GUIManager.Open(ScreenLayer.Popup, _SettingsPanel);
GR.GUIManager.Close(_SettingsPanel);
```

`GUIManager` はシングルトンです。シーン内のいずれかの GameObject にアタッチしておく必要があります。

### Ark.Diagnostics — パフォーマンス表示

```csharp
using Ark.Diagnostics;

PerformanceOverlay.Show(); // 画面左上に FPS / CPU(ms) / GPU(ms) を表示
```

シーン内の GameObject に `PerformanceOverlay` を直接アタッチしても構いません。FPS は 0.5 秒ごと、CPU（全体・メインスレッド・レンダースレッド）と GPU の時間は `3.21ms(ave. 3.05ms)` のように「直近1フレームの値(ave. 3 秒ごとの平均)」で表示します。`Fps` / `CpuFrameTime` / `CpuMainThreadFrameTime` / `CpuRenderThreadFrameTime` / `GpuFrameTime` プロパティからも読めます。

CPU / GPU の時間は `FrameTimingManager` から取得するため、ビルドでは **Player Settings > Other Settings > Frame Timing Stats** を有効にしてください。GPU 時間を取得できない環境では `N/A` と表示されます。

### Ark.Diagnostics — コミット番号とシーン名の表示

```csharp
using Ark.Diagnostics;

CommitNumberOverlay.Show(); // PerformanceOverlay の下に「Rev. 151 / Stage: Battle」を表示
```

番号は最初のコミットからの数で、コミットしていない変更があると末尾に `+` が付きます。`CommitNumber.Read()` で文字列だけを取得することもできます。エディタでは git に問い合わせ、ビルドではビルド時に埋め込んだ値を読みます（ビルドの間だけ `Assets/ArkGenerated` を作り、終わると消します。ビルドが失敗して残った場合は、次のビルドで消えます）。

### Ark.Character — 人型の移動

```csharp
using Ark.Character;

_Mover.Move(velocity * Time.deltaTime); // CharacterController.Move と同じ使い方
if (_Mover.IsGrounded) Jump();
```

`CharacterController` は足元のメッシュの三角形をすべて集めるため、細かいメッシュの上では重くなります。`CharacterMover` はカプセルと球のキャストだけで動くので、その影響を受けにくくなっています。軽い Rigidbody は体で押せます。重力は掛からないため、`Move` に渡す移動量に含めてください。

### Ark.Audio — 効果音

```csharp
using Ark.Audio;

SoundRolloff.Apply(_AudioSource, near: 2f, far: 40f); // 2m までは元の大きさ、40m で完全に消える
```

```csharp
[SerializeField] private ClipSet _HitSounds; // 音のまとまり。直前と同じ音は選ばれない

_Voices = new VoicePool(transform, 4, _MixerGroup, near: 2f, far: 40f); // AudioSource を4つ作って順番に使う
_Voices.Play(_HitSounds, hitPoint, pitchVariation: 0.07f);
```

### Ark.Mathematics — 自作の数学ライブラリ

```csharp
using Ark.Mathematics;

var reflected = Vec3.Reflect(velocity, normal);
```

## テスト

- `Ark.Mathematics` は Unity Test Framework（EditMode）でテストされています。`Window > General > Test Runner` から実行できます
- `Ark.Character` / `Ark.Audio` / `Ark.Diagnostics` のテストは `Tests/` にあり、同じく EditMode で実行できます
- リポジトリ直下の `MathTests/` は、Unity を開かずに同じテストを実行するための別プロジェクトです（`dotnet run --project MathTests`）
