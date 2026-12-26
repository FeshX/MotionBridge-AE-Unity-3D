[English](INSTALL.md) · [简体中文](INSTALL.zh-CN.md) · **日本語** · [한국어](INSTALL.ko.md)

# MotionBridge · AE → Unity 3D

## インストールと初回の読み込み

ZIP 全体を移動せずに使える場所に展開します。初回は AE プロジェクトのコピーと Unity の空のシーンでお試しください。動作確認環境は Windows、After Effects 2024／2025、Unity 6.3 LTS（6000.3.24f1、uGUI 2.0）です。

1. **After Effects**　「ファイル → スクリプト → スクリプトファイルを実行」から `ae/FeshX_MotionBridge.jsx` を開きます。補助スクリプト 4 本は同じフォルダーに置きます。ドッキングする場合は、AE のインストール先にある `Scripts/ScriptUI Panels/` に本体を、その下の `MotionBridge/` に補助スクリプトを配置します。AE を再起動して「ウィンドウ」から開きます。
2. **Unity**　Package Manager で **＋ → Install package from disk…** を選び、`unity/Packages/com.feshx.motionbridge/package.json` を指定します。インストール後もフォルダーを残してください。コンパイルが終わったら **Tools → FeshX MotionBridge → Open Window · 打开窗口** を選びます。
3. **表示言語**　各パネルで **Auto / 自动**、**简体中文**、**English** を個別に選択、保存できます。自動設定では AE のスクリプト環境または Unity が取得したシステム言語が中国語の場合は簡体字、それ以外は英語で表示します。Unity のメニューは英中併記です。レポートの言語を変更するには再度読み込んでください。

## 3D モーションを再生する（実験機能）

1. AE で短いワークエリアを設定します。まずは正方形ピクセルのコンポジションで、3D レイヤー 1 枚と全区間で有効な透視カメラ 1 台を使います。カメラが切り替わる場合は区間ごとに書き出します。
2. パネルでコンポジションの情報を更新し、レイヤーの範囲と書き込み可能な既存フォルダーを選び、**Sample work area motion (experimental)** を押します。
3. 書き出した `Motion-*.json` を Unity の `Assets` にコピーします。Project からセクション **01** の **Motion JSON** にドラッグし、**Create motion hierarchy** を押します。
4. 各レイヤーの RectTransform に RawImage を追加し、元のサイズに合うテクスチャを割り当てます。読み込んだカメラの描画対象レイヤーと出力先を設定してから有効にします。他のカメラが上書きしていないか確認してください。
5. 再生モードに入ります。`MotionBridgeSamplePlayer` のフレーム番号はワークエリアの先頭が 0 です。`Seek(0)` で先頭を確認し、`Play(0)` で先頭から再生できます。

JSON には各フレームの変換、不透明度、カメラの計算結果が入ります。素材、ネストしたコンポジションの接続、エフェクトは別途設定します。複雑な効果は必要な部分だけ AE で画像に焼き込めます。元のエクスプレッションと編集可能なイージング曲線は AE に残ります。

## 指定フレームを操作できるメニューにする

1. クラシック 3D のコンポジションで切り替えたいフレームに移動します。正方形ピクセル、作業用スペース「なし」、被写界深度をオフにしたアクティブカメラ 1 台を使います。ボタンにする外側の 3D プリコンポジションを選び、コラップストランスフォームをオフにします。外側のレイヤーは描画モードを通常にし、マスク、トラックマット、エフェクトを使わないでください。
2. **Export layered handoff · Selected precomps as buttons** を押します。Unity の **02** で `manifest.json` を含むフォルダーを選び、**Import** を押します。
3. 生成されたプレハブをシーンに配置し、カメラ、EventSystem、クリック範囲を確認します。各 Button の **On Click** に処理を登録します。
4. メニューを事前に読み込み、プレイヤーの `Completed` イベントまたは動画の終了時に表示します。ホバー演出、効果音、遷移先は Unity 側で設定します。

## 困ったときは

- **出力されない**　アクティブなコンポジションと、AE のスクリプトおよび出力先の書き込み権限を確認します。未完成の `.partial` ファイルは使えません。
- **Game ビューに何も映らない**　テクスチャとカメラを確認します。画像付きメニューには分割書き出しの手順を使います。
- **位置がずれる**　フレーム番号、縦横比、カメラを確認します。読み込みレポートは Unity プロジェクトの `Logs/MotionBridge/` にあります。

[プロジェクト](https://github.com/FeshX/MotionBridge-AE-Unity-3D) · [不具合の報告](https://github.com/FeshX/MotionBridge-AE-Unity-3D/issues)
