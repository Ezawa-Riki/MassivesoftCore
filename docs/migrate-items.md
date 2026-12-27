# 旧物品配置转换

使用 Python 3.10 或更高版本，仅需标准库。在项目根目录执行以下命令。

```powershell
python tools/migrate_items.py "D:\path\ISOH.json"
```

上例在**源文件所在目录**生成 `D:\path\ISOH.converted.json`。可用 `-o` 指定其他输出路径，输出目录不存在时会创建。已有输出需要显式添加 `--force`，即使启用此选项也不能覆盖输入文件。如果子 Mod 会扫描目录下的全部 JSON，启动前请确保只加载新旧文件中的一份，避免重复注册物品。

核心库会在内存中统一新旧规则，使用旧 JSON 不强制运行本脚本。`overrideProperties.Slots` 先整体替换，随后才执行旧版或新版的复制、追加操作。

支持单个物品对象或按名称组织的物品字典。输入须为 UTF-8 JSON，可带 BOM。保留字典顺序和已有 `$schema`，若输出换了目录，请核对相对路径。脚本不排序，引用文档中稍后注册的来源会提示警告。外部数据库中的 ID 和槽位是否存在需要在加载时确认。

## 示例

- [精简旧配置](../tools/examples/legacy.json) 和 [转换结果](../tools/examples/legacy.converted.json) 使用虚构 ID，展示复制、改名、显式 false、追加兼容项及冲突合并。
- [ISOH 转换结果](../tools/examples/ISOH.converted.json) 包含 49 件物品。旧文件可用同一脚本重新生成对应输出。

## 转换规则

脚本原样保留完整槽位名及大小写。例如 `mod_scope` 生成 `Slots[mod_scope]`，`scope` 生成 `Slots[scope]`，两者互不替代。

| 旧字段 | 新字段 |
| --- | --- |
| `overrideProperties.Slots`、`Chambers`、`Cartridges` | 保留在 `overrideProperties`，保留空数组、所有过滤器及内部数据，仅移除槽位本身的 `_id`、`_parent` |
| `copySlot`、`copySlots` | `modifySlots.Slots.copy`，按来源 ID 和槽位名生成 from，改名时写 name，required 转为 `overrideProperties._required` |
| `copySlots[].itemsAddtoSlot` | `modifySlots.Slots.override.<新槽位名>.Filter.add`，已有同路径的 `modifyArrays` 规则时追加到该规则 |
| `addSlot`、`addSlots` | `modifySlots.Slots.add` |
| `overrideProperties` 内的 ConflictingItems、TargetItemFilter、显式过滤器路径 | `modifyArrays.<路径>.override` |
| `scriptedConflictingInfos` | `modifyArrays.ConflictingItems.merge` 和 `add` |
| `weaponCloneChamberCompatibility` | 从来源 Chambers[0].Filter 覆盖所有 Chambers[*].Filter |
| `magCloneCartridgeCompatibility` | 从来源 Cartridges[0].Filter 覆盖 Cartridges[0].Filter |
| `addtoModSlots`、`modSlot`、`addtoConflicts` | `compatibility.inherit`，保留槽位范围与冲突开关 |
| `ammoCloneCompatibility` | 对 Slots、Chambers、Cartridges 继承兼容性 |
| `addToPrimaryWeaponSlot`、`addToHolsterWeaponSlot` | `compatibility.addTo`，使用默认玩家装备模板 ID |

来源为克隆模板时使用 `$base`，否则使用 `$[物品ID]`。旧版复制或新增开关未开启时，对应列表不生效，脚本会提示并跳过。预设、商人数据、本地化、普通属性及有顺序的数值数组保持原样，不猜测数值表达式。

上一版转换器把整组数组或来源引用写在 `modifySlots.<集合>.override` 中。对这些文件再运行一次脚本，脚本会将整组覆盖移回 `overrideProperties`。按名称的 `override` 保留原位，`Filter` 只接受显式操作对象。同一路径出现两个不同的 override 时停止转换。不要同时用不同路径指向同一目标。数组规则只在注册期间执行一次，最终排除请使用 `compatibility.removeFrom`。若项目自定义了玩家装备模板 ID，请调整转换后的 addTo 目标。

执行 `python tools/test_migrate_items.py` 可运行转换器回归测试。编辑语法详见 [物品编辑指南](item-editing.md)。
