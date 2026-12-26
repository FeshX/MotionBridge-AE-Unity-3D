[English](README.md) · [简体中文](README.zh-CN.md) · **日本語** · [한국어](README.ko.md)

# MotionBridge · AE → Unity 3D

**After Effects の 3D レイヤーとカメラの動きを Unity で再生し、そのまま操作できるメニューにつなげます。**

**[両プラグインをダウンロード v0.2.0](https://github.com/FeshX/MotionBridge-AE-Unity-3D/releases/download/v0.2.0/MotionBridge-AE-Unity-3D-v0.2.0.zip)** · [インストールと初回の読み込み](INSTALL.ja.md) · [Unity UPM](unity/Packages/com.feshx.motionbridge/) · [AE JSX](ae/)

| AE と Unity の同一フレーム比較 | Unity でボタンを操作 |
| :---: | :---: |
| ![仕切りの左に AE、右に Unity のレンダリング結果を表示](docs/media/wipe.gif) | ![ボタンをクリックして別のシーンに移動し、メニューに戻る様子](docs/media/click.gif) |

## 用途に合わせた 2 つの取り込み方法

| 目的 | After Effects | Unity |
| --- | --- | --- |
| **3D モーションを再生する（実験機能）** | ワークエリア内のレイヤーのトランスフォーム、アンカーポイント、不透明度、カメラのズームをフレームごとに記録します。 | モーション JSON を読み込み、テクスチャを割り当ててカメラを有効にします。`MotionBridgeSamplePlayer` で再生やフレーム指定ができます。 |
| **指定フレームをメニューにする** | 目的のフレームでボタンにしたい 3D プリコンポジションを選び、背景とボタンを分けて書き出します。 | `manifest.json` が入ったフォルダーを読み込んで uGUI プレハブを作成し、各ボタンにクリックイベントを設定します。 |

それぞれ単独で使えるほか、メニューを事前に読み込み、アニメーション終了時に切り替えることもできます。オープニング動画がある場合はメニューの書き出しだけで十分です。モーション JSON には各フレームの計算結果が入ります。素材、ネストしたコンポジション、エフェクトは別途設定します。元のイージング曲線とエクスプレッションは AE に残ります。透視カメラは 1 区間につき 1 台とし、切り替わる箇所で分割してください。

## パネルの表示言語

初期設定は **Auto / 自动** です。AE ではスクリプト環境、Unity ではシステムの言語を参照し、中国語環境では簡体字、それ以外では英語で表示します。**English** または **简体中文** に手動で切り替えると、各アプリが個別に設定を保存します。レイヤー名や素材内の文字は変わりません。

<details>
<summary>英語版と簡体字中国語版のパネルを見る</summary>

| After Effects | Unity |
| :---: | :---: |
| ![MotionBridge AE (en)](docs/media/ae-panel-en.jpg) | ![MotionBridge Unity (en)](docs/media/unity-panel-en.jpg) |
| [AE · 简体中文](docs/media/ae-panel-zh.jpg) | [Unity · 简体中文](docs/media/unity-panel-zh.jpg) |

</details>

## 使用例 · AE の 2 画面表示から Unity のシーンへ

個人制作ゲーム『代神行窃』での使用例です。ダウンロードには AE の書き出しパネル、Unity のエディターおよびランタイムパッケージ、インストールガイドが含まれます。ゲーム本体と画像素材は別です。

**After Effects**　左のカスタムビューで各レイヤーの位置関係を、右のアクティブカメラで合成結果を確認できます。

![After Effects · 左のカスタムビューで各レイヤーの位置関係を、右のアクティブカメラで合成結果を確認できます。](docs/media/after-effects.png)

**Unity**　左上の Scene ビューでは背景を非表示にして、キャラクターと UI 平面の距離を見やすくしています。左下の Game ビューはカメラの出力です。右側のヒエラルキーを展開すると、編成や任務などのボタンを個別に選択できます。

[![Unity · Scene / Game / Hierarchy / Inspector](docs/media/unity-editor.jpg)](docs/media/unity-editor.jpg)

[Unity の原寸画像](docs/media/unity-game.png) · [左右比較動画](comparisons/score-menu/Compare.mp4) · [フレーム別データとオフライン比較ツール](comparisons/score-menu/)

### このカットの再現精度

対象は 749〜1199 フレーム、1920 × 1080、60 fps です。GIF は抜粋です。測定には **全 451 組の PNG 画像** を使いました。

| 測定項目 | 平均 | P99 |
| --- | ---: | ---: |
| [3D 平面 15 枚、計 27,060 頂点の投影位置の誤差](comparisons/score-menu/geometry.json) | 0.000318 px | 0.000610 px |
| [RGB 各チャンネルの絶対差](comparisons/score-menu/pixels.json) | 0.466 / 255 | 8 / 255 |

頂点の誤差は位置だけを測った値です。この例では AE で書き出したマスク、文字、部分的なワイプ用のテクスチャを使い、レンズぼかしと変位を Unity で近似しています。数値はこのカットに限った結果です。

---

動作確認環境は Windows、After Effects 2024／2025、Unity 6.3 LTS です。Unity パッケージ ID は `com.feshx.motionbridge` です。

[開発資料（中国語）](docs/development.md) · [サンプルデータ](fixtures/) · [不具合の報告](https://github.com/FeshX/MotionBridge-AE-Unity-3D/issues)
