# CopyAndCompress
リリーステンプレートフォルダへDLLをコピーし、それをdistフォルダへ圧縮して出力するツールです。
## 使い方
1. `CopyAndCompress.exe`をダブルクリックして起動します。
2. ビルド設定（Debug / Release）を選択します。選択されたビルド設定のDLLがリリーステンプレートフォルダへコピーされます。
3. 初回起動時は、既定の設定で続行してよいか聞かれます。続行してよければ"y"とだけ入力して確定してください。
4. コピー/圧縮が開始されます。
5. エラーが発生しなければ成功です。
## 動作に必要な環境変数
以下の環境変数が設定されていない場合、正常に動作しません。
- TOHF_DllTemp
- TOHF_BepInExBundleTemp
- TOHF_SourceCode_Folder

各環境変数の詳細や環境変数の追加方法については、[こちら](https://github.com/ToritenKabosu/TownOfHost-Fun/wiki/%E7%92%B0%E5%A2%83%E5%A4%89%E6%95%B0%E3%81%AB%E3%81%A4%E3%81%84%E3%81%A6)を参照してください。
