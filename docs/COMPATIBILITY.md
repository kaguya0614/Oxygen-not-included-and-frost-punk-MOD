# 相容性規劃與實測紀錄

## 1. 必備 DLC
* **寒霜行星包（The Frosty Planet Pack / `DLC2_ID`）**：本 MOD 標記為需 DLC2（`requiredDlcIds = DlcManager.DLC2`），原生使用 `Tallow`、`Campfire`、`IceKettle` 及谷神星冰種。

## 2. 與 `Fear the Darkness`（`3830610685`）相容性紅線
1. **禁止修改底層光照計算**（如 `LightGridManager`、`Grid.LightIntensity` 補丁）。
2. **禁止修改戰爭迷霧（FoW）或概覽透視邏輯**。
3. 所有發光建築一律掛載原版標準 `Light2D` 元件，透過啟停 `Light2D.enabled` 與調整 `Range` / `Lux` 實現燃燒發光與熄火變暗。
4. 未來 Phase 3 的「熱能石」絕不佔用 `Head`、`Suit` 或 `Clothing` 裝備槽，確保與 `Headlamp Helmet`、`Warm Coat`、`Atmo Suit` 完全共存；「暖石檢查點」不攔截 `PathFinder` 尋路，可安全與 `Helmet Checkpoint` 並排。

## 3. 搭配模組清單
| 模組 | Workshop ID | 相容性備註 |
| :--- | :---: | :--- |
| Fear the Darkness | `3830610685` | Phase 1 實機驗證 `Light2D` 安全亮區判定 |
| Mod Updater | `2018291283` | 無衝突 |
| Plan Buildings Without Materials | `1717526174` | 使用標準 `IBuildingConfig` 註冊，天然支援 |
| Show Building Ranges | `1960996649` | 標準 `Light2D` 與 `DirectVolumeHeater` 可被正確顯示 |
| Bigger Camera Zoom Out | `1717463209` | 無衝突 |
| Diseases Restored | `1911357229` | 無衝突（冰塊融化保留原冰病菌傳遞） |

## 4. Phase 1 實機驗證清單
- [ ] 遊戲啟動載入 `Frost Hearth` 無紅字報錯（確認 `U60-766861` 相容）。
- [ ] Mod 選單可開啟 `Frost Hearth` 的 PLib 設定視窗並儲存設定。
- [ ] 繁體中文／英文介面文字正常顯示，無 `MISSING.STRINGS` 鍵名。
- [ ] **光照 PoC**：在 `Fear the Darkness` 啟用下，複製人站於點燃的「前哨燃火盆」光圈內不扣黑暗傷害；拔除氧氣待其熄滅後立即恢復黑暗狀態，且氧氣恢復後不會自動復燃，須複製人手動點火。
- [ ] 切換前哨燃火盆的木材／煤炭／油脂選項，確認 `ManualDeliveryKG` 搬運目標、光圈大小與耗氧／排 CO₂ 正常切換。
- [ ] **T0 原始融冰鍋**：放入冰／雪／碎冰後燃燒發出 2 格微光並從液管穩定輸出 `+6°C` 清水；勾選汙冰／濃鹽冰後輸出對應汙水／濃鹽水；缺氧時熄火須手動重燃。
- [ ] **原版補丁驗證**：原版柴火爐（`Campfire`）在無氧密閉室內會熄滅且光圈縮為 2 格；關閉設定開關並重啟後恢復原版行為。
