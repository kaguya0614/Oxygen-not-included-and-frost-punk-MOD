# Frost Hearth（冰封暖爐）— [已封存 / Archived]

> **狀態**：**已封存（v0.7.2-archived）**  
> 本專案為 *Oxygen Not Included*（`U60-766861+` / 寒霜行星包 `DLC2`）之原型模組開發紀錄。因實測後認為《冰汽時代》式玩法與《缺氧》原生物理與遊戲節奏契合度不佳，決定於 `v0.7.2` 停止開發並封存留檔。

## 專案內容總覽

- **21 棟自訂建築**（`src/Buildings/`）：
  - 前哨燃火盆（`ExpeditionBrazier`）
  - 0～4 階谷神星融冰機（`IceMelterT0` ～ `IceMelterT4`）
  - 1～4 階中央能量塔（`ThermalCoreT1` ～ `ThermalCoreT4`）
  - 水暖／蒸氣散熱柱（`HydronicRadiator`、`SteamRadiator`）
  - 背景層工業廢熱熱泵（`ThermalScavenger`）
  - 休憩火塘＋共用熱能石池與檢查點（`CommunalHearth`、`ThermalStoneCheckpoint`）
  - 1～4 階定向探照燈（`SearchlightT1` ～ `SearchlightT4`）
  - 自動堆肥機與無菌軟泥培養器（`AutoComposter`、`SlimeCultivator`）
- **核心系統**（`src/Core/`、`src/Patches/`）：
  - 100% 質量守恆燃燒與氧氣管線優先／環境補吸（`CombustionController`、`OxygenIntakeHelper`）
  - 360° 直接氣體供暖與隔熱磚阻隔（`DirectAirThermalZone`）
  - 星球熱量流失與極地寒潮系統（`PlanetaryHeatDrainManager`）
  - 14 棟原版／DLC 燃火與有氧發酵建築補丁（`VanillaHardcorePatches`）
  - 100% 繁體中文本地化（`assets/strings/zh_hant.po`）
- **美術與工具**（`assets/`、`tools/`）：
  - 7 棟自製 ONI `KAnim`（`BILD v10` + `ANIM v5`）與模組封面 `assets/preview.png`
  - C# 貼圖轉 ONI `KAnim` 編譯工具（`tools/KanimBuilder.cs`）
  - 自動建置、稽核與部署腳本（`scripts/deploy.ps1`、`scripts/verify_build.ps1`）

## 封存備註

- 已自本機 ONI `mods/Dev/oni-frost-hearth` 移除，避免遊戲誤載。
- 編譯產物、NuGet 套件與 ONI 本體參考 DLL 皆已透過 `.gitignore` 排除，僅保留完整原始碼、設計文件與素材資產於 Git 紀錄中。
