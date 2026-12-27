# SPT 5.0 迁移记录

本阶段迁移开发环境、加载接口和数据库访问。目标是示例项目所用的 `5.0.0-pre.202612031808`，未验证其他预发布版或正式版。下文的 API 和默认值来自该版本程序集、随包 XML 说明及本地测试。模板结构来自 `0.16.9.0.40087 → 1.3.5.1.48982` 对比报告，两者的覆盖范围不同。

## 构建和接入

使用 .NET 10 SDK。主项目的 `SptPackageVersion` 统一控制 `SPTushonka.Common`、`SPTushonka.DI`、`SPTushonka.Server.Core`。命名空间仍以 `SPTarkov` 开头。子 Mod 也需升级依赖并重新编译。Mod GUID 不变，元数据改用 `IModMetadata`，支持范围为 `~5.0.0`，未使用 Prepatcher。

```powershell
dotnet restore tools/SchemaGenerator/SchemaGenerator.csproj
dotnet build MassivesoftCore.sln -c Release --no-restore
dotnet run --project tools/SchemaGenerator --no-restore
```

普通物品仍在调用时上架。建议子 Mod 在以下阶段注册，以便示例中 `TraderRegistration + 1` 注册的商人先就绪。若目标商人更晚注册，还需协调子 Mod 顺序。不要在构造函数里读取数据库。

```csharp
using MassivesoftCore;
using MassivesoftCore.Services;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;

[Injectable(TypePriority = MassivesoftLoadOrder.ItemRegistration)]
public class RegisterItems(ItemCreationService items) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // 在这里读取配置，对每个物品调用 items.AdvancedCreateItemFromClone(details)。
        return Task.CompletedTask;
    }
}
```

| 时点 | 优先级 | 用途 |
| --- | ---: | --- |
| SPT Preload | 100000 | 官方物品示例采用此阶段 + 1，不依赖商人 |
| SPT TraderRegistration | 300000 | 商人注册 |
| MassivesoftLoadOrder.ItemRegistration | 301000 | 本库推荐的子 Mod 注册时点 |
| MassivesoftLoadOrder.FinalizeItems | 499000 | CorePostLoader 先应用兼容性映射，再上架排队的预设 |
| SPT HandbookCallbacks / TraderCallbacks | 500000 / 700000 | 图鉴及商人回调 |
| SPT PresetCallbacks / RagfairCallbacks | 800000 / 900000 | 预设及跳蚤市场回调 |

两个 Massivesoft 优先级是本项目选择。实际缓存建立时机及其他 Mod 的执行顺序还需要在目标服务器验证。在 FinalizeItems 之后加入的映射和预设不会自动补处理。

## 数据库和服务 API

移除 `CoreLoader`、`CoreDatabase.Initialize()` 和 `CoreDatabase`。子 Mod 直接注入下表中的类型，表类型位于 `SPTarkov.Server.Core.Models.Spt.Tables`。表的部分引用只能在初始化时赋值，请在现有集合上操作。

| 原 CoreDatabase 成员 | 新依赖及访问路径 |
| --- | --- |
| Items、Handbook | `TemplateTable.Items`、`TemplateTable.Handbook.Items` |
| Globals、Presets | `GlobalTable.Configuration`、`GlobalTable.ItemPresets` |
| Traders | `TradersTable` 本身是以 MongoId 为键的字典 |
| Buffs | `GlobalTable.Configuration.Health.Effects.Stimulator.Buffs` |
| Crafts | `HideoutTable.Production.Recipes` |
| Locales | `LocaleTable.Global`，仍通过 AddTransformer 处理 |
| ModPath | `MassivesoftCore.Services.ModPaths.ModPath`，返回核心库目录 |

- `ISptLogger<T>` 位于 `SPTarkov.Common.Models.Logging`，`ModHelper` 位于 `SPTarkov.Server.Core.Helpers.Server`。
- `CustomItemService` 位于 `SPTarkov.Server.Core.Services.Modding.Custom`。克隆返回 `CreateItemResult`，含 Success、ItemId 和 Errors。失败或模板未写入时停止后续处理。可选参数 callingAssembly 可指定调用方程序集，本阶段沿用默认行为。
- `Mastering.Templates` 是 `IEnumerable<MongoId>`。新增模板时重新赋值，避免只处理 List。预设和熟练度模型均在 Tables 命名空间。
- `AdvancedNewItemFromCloneDetails.Buffs` 和 `ItemContentService.AddBuffs` 使用 `Dictionary<string, List<StimulatorBuff>>`。元素类型位于 `SPTarkov.Server.Core.Models.Spt.Tables.Globals`。JSON 仍是按名称分组的数组，子字段按新版 Schema 校验。
- `BarterScheme.Template` 不再可重写。反序列化模型仍默认使用卢布，可显式指定 `_tpl`。

## 配置兼容

SPT 原生模型要求 NewId、ItemTplToClone、ParentId、NewItemName 和 Locales。核心库保留双 ID 的简写。C# 可用 `new AdvancedNewItemFromCloneDetails(newId, itemTplToClone)`，使用无参构造器时需按 SPT 要求填齐成员。JSON 使用 SPT 的 MongoId 转换器，裸用 System.Text.Json 默认选项不能将字符串转换为 MongoId。

- 两个 ID 必填，均为 24 位十六进制字符串。缺省父类由来源物品提供。请省略未指定的 parentId，不能写 null。空值判断使用 `IsEmpty`，`new MongoId()` 会产生新 ID。
- 未提供 newItemName 时使用 `massivesoft_<newId>`，未提供 locales 时使用空字典。正式物品建议显式提供名称和本地化。
- addToHandbook、addToFleaPriceDb、addToWeaponShelf 默认均为 true。关闭 addToHandbook 时跳过图鉴父类推断。子 Mod 的原有开关默认值保持不变。
- Schema 顶层属性从 45 个增至 49 个，新增上述三个开关以及 newItemName。保留 8 条原有业务规则。overrideProperties 的属性从 480 个增至 513 个。Schema 表示可接受的模型结构，不能保证所有组合都能在客户端使用。

## 后续进度与核对清单

| 优先项 | 现有证据和后续验证 |
| --- | --- |
| 局部属性覆盖 | 18CustomItemService 提醒部分属性对象可能清零继承值；实测新建 TemplateItemProperties 时 Width、Height、StackMaxSize 都为 0。已改用稀疏 JSON 覆盖，保留未指定属性。当前 Schema 共 54 个顶层字段，参见 [物品编辑指南](item-editing.md)。 |
| 父类 | 报告中 4462 个旧物品 ID 均保留，726 件换直接父类。Headwear 分成 Helmet、Hat 等，Vest 分成 ChestRig、PlateCarrier 等。避免按旧类别批量替换，按实际 ID 核对显式 parentId。图鉴分类单独验证。 |
| 槽位 | Slot 新增 IsPlateSlot、IsPatronSlot。已改为深拷贝，支持多过滤器选择，使用完整物品 ID 生成稳定槽位 ID。仍需实际客户端验证挂载点。 |
| 模型和数据差异 | 实际模板移除了 DropSoundType，但该预发布版仍有可空枚举。Drugs 的 effects_health 在报告中出现数组，程序集声明为字典。保留原始样本做反序列化测试，不能仅凭结构报告删除成员。 |
| 商人和加载 | 验证延迟注册的自定义商人、同一物品多商人、预设父子 ID、重复上架、跳蚤市场缓存。确认子 Mod 调用时缓存归属是否需要显式传入 callingAssembly。 |
| 内容数据 | 检查旧 Buff 和配方的必填字段。StimulatorBuff 要求 AbsoluteValue、BuffType、Chance、Delay、Duration、SkillName、Value。检查全局语言表变换、图鉴缺项和配方在客户端的表现。 |

已用临时程序验证双 ID JSON、显式名称/父类/本地化、缺失 ID、服务构造和优先级、模板及图鉴继承、延迟兼容性、非 List 熟练度和商人写入。使用实际 SPT 模型、内存表及模拟依赖，未运行真实 SPT 加载器或完整原生克隆流程。
