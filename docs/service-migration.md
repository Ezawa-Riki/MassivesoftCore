# Service 拆分与 API 迁移指南

> 本文记录 SPT 4.x 阶段的拆分。5.0 已移除 CoreDatabase 并更改加载时序，请以 [SPT 5.0 迁移记录](spt-5-migration.md) 为准。

## 子 Mod 如何迁移

原来的 `MassivesoftCoreClass` 已移除。引用新 DLL 后，添加 `using MassivesoftCore.Services;`，把构造函数中的依赖换成实际用到的服务，并重新编译子 Mod。程序集名称不变。原有 JSON 模型仍位于 `MassivesoftCore`，无需改 JSON 文件。

如果只调用 `AdvancedCreateItemFromClone`，只需注入 `ItemCreationService`。下面的示例展示一个子 Mod 的注册方法，调用时机见下一节。

```csharp
using MassivesoftCore;
using MassivesoftCore.Services;

public class MyItemRegistration(ItemCreationService items)
{
    public void Register(AdvancedNewItemFromCloneDetails details)
    {
        items.AdvancedCreateItemFromClone(details);
    }
}
```

如需额外上架商品，再注入 `TraderAssortService`，用 `traders.AddItem(...)` 代替 `core.ItemAddtoTrader(...)`。若配置中已经开启 `addtoTraders`，无需重复调用。所有服务均由 SPT 以单例方式注入，手动创建的实例不会共享上架队列、已加载 ID 或兼容性映射。

## 生命周期

| 原类型或方法 | 新入口 | 行为 |
| --- | --- | --- |
| `MassivesoftCoreClassLoading`、`MassivesoftCoreClass.OnLoad` | `CoreLoader.OnLoad` → `CoreDatabase.Initialize` | 在 `PostDBModLoader` 缓存 SPT 数据库引用及 Mod 路径 |
| `MassivesoftCoreClassAfterSubModLoaded`、`MassivesoftCoreClass.PostLoad` | `CorePostLoader.OnLoad` | 在 `PostDBModLoader + 10` 先执行 `CompatibilityService.ApplyPendingMappings`，再执行 `TraderAssortService.PublishQueuedPresets` |

子 Mod 应在两次回调之间注册物品，例如使用 `OnLoadOrder.PostDBModLoader + 1`。在构造函数中只接收依赖，等数据库初始化后再读写。普通商品立即上架，预设商品允许先排队、后注册预设，需在第二次回调前完成注册。

## 公开方法对照

以下旧方法均来自 `MassivesoftCoreClass`。除标记为静态的方法外，均通过对应服务实例调用。

| 旧方法 | 新调用位置 |
| --- | --- |
| `AdvancedCreateItemFromClone` | `ItemCreationService.AdvancedCreateItemFromClone` |
| `GetHandbookParent` | `ItemCreationService.TryGetHandbookParent` |
| `GetMasteringByName` | `MasteryService.TryGetMastery` |
| `WeaponCopyMastering` | `MasteryService.CopyMastery` |
| `WeaponAddPreset` | `PresetService.AddPreset` |
| `ItemGetSlotByName` | `ItemSlotService.TryGetSlot` |
| `ItemHasValidSlots` | 静态 `ItemSlotService.HasSlots` |
| `ItemHasValidChambers` | 静态 `ItemSlotService.HasChambers` |
| `ItemHasValidCartridges` | 静态 `ItemSlotService.HasCartridges` |
| `ModAddtoSlot` | `ItemSlotService.AddToSlot` |
| `ProcessItemSlots` | `ItemSlotService.UpdateSlotIds` |
| `ModAddtoSlotClone` | `CompatibilityService.RegisterModClone` |
| `AmmoCloneCompitability` | `CompatibilityService.RegisterAmmoClone` |
| `WeaponCopyChambers` | `CompatibilityService.CopyChamberFilters` |
| `MagCopyCartridges` | `CompatibilityService.CopyCartridgeFilter` |
| `AddScriptedConflictingList` | `CompatibilityService.AddScriptedConflicts` |
| `ItemAddtoTrader`（两种重载） | `TraderAssortService.AddItem` |
| `AssortsAddtoTrader` | `TraderAssortService.AddAssort` |
| `PresetAddtoTraders` | `TraderAssortService.QueuePreset` |
| `AddBuffs`、`AddCrafts` | `ItemContentService.AddBuffs`、`ItemContentService.AddCrafts` |
| `AddAdditionalLocales` | `ItemContentService.AddLocales` |

使用命名实参时也要更新参数名。登记配件的 `idtoAdd`、`modSlotName`、`CloneConflicts` 分别改为 `id`、`slotNames`、`cloneConflicts`。三个静态检查方法的 `tplItem` 改为 `item`。内容服务的 `Buffs`、`Crafts`、`NewLocales` 改为 `buffs`、`crafts`、`locales`。

## 字段和属性

| 旧名称 | 新位置 | 访问方式 |
| --- | --- | --- |
| `DBItems`、`DBTraders` | `CoreDatabase.Items`、`CoreDatabase.Traders` | 可修改集合内容，引用由服务初始化 |
| `DBGlobals`、`DBPreset` | `CoreDatabase.Globals`、`CoreDatabase.Presets` | 同上 |
| `DBHandbook`、`DBBuff` | `CoreDatabase.Handbook`、`CoreDatabase.Buffs` | 同上 |
| `DBCrafts`、`DBlocales` | `CoreDatabase.Crafts`、`CoreDatabase.Locales` | 同上 |
| `pathToMod` | `CoreDatabase.ModPath` | 只读 |
| `DefaultTrader` | `TraderAssortService.DefaultTraderId` | 可读写 |
| `playerInventoryId` | `ItemSlotService.PlayerInventoryId` | 可读写 |
| `ListLoadedItem` | `ItemCreationService.LoadedItemIds` | 只读列表 |
| `ListLoadedAssort` | `TraderAssortService.LoadedAssortIds` | 只读列表 |
| `strAllSlots`、`strConfilctingItems`、`strAmmo` | `CompatibilityService` 内部常量 `AllSlots`、`Conflicts`、`Ammo` | 通过 `RegisterModClone` 和 `RegisterAmmoClone` 登记规则 |

## 内部实现

- `AdvancedCreateItemFromClone` 保留旧版小写预设字段优先级。`TryPrepareClone` 负责重复 ID、克隆来源和图鉴父级检查。失败时结束创建，可选配置的原有报错分支继续执行后续步骤。
- 克隆后依次处理商人报价、槽位、配件兼容登记、熟练度、预设、弹药相关配置、Buff 和配方、额外货架、脚本冲突、本地化、玩家装备槽位。最后更新槽位 ID 并记录已加载物品。
- `ItemCopySlot`、`ItemAddSlot` 改为 `CopySlots`、`AddSlots`。`TryGetItem` 改用字典的 `TryGetValue`。
- `InfoCompatibilityMapping` 改为 `_mappings`，由 `RegisterMapping` 按需建立。`ProcessCompatibilityInfo`、`ApplyInfoCompatibility` 改为 `ApplyPendingMappings`、`ApplyMapping`。
- `PresetToTraderInfos`、`PresetToTraderInfo`、`ProcessPresetToTrader` 分别改为 `_pendingPresets`、`PendingPreset`、`PublishQueuedPresets`。`GenerateValidAssortId`、`GenerateValidTraderSingleItem` 改为 `CreateAssortId`、`CreateAssortItem`。货币定价重载复用交易方案重载。
- 移除未使用的 `JsonUtil`、`FileUtil`、`HandbookHelper` 注入。日志按服务分类。`ModMetadata.License` 的可空性标注与基类对齐，值仍为 `MIT`。
- 对 SPT 可为空的配方列表增加保护。如果 `CoreDatabase.Crafts` 为空，`AddCrafts` 记录错误并跳过这一步，避免空引用中断注册。
