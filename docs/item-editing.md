# 物品属性和槽位编辑

以下示例用于 SPT 5.0。子 Mod 逐条调用 `ItemCreationService.AdvancedCreateItemFromClone`，应按 JSON 文档顺序注册，来源必须已存在于数据库。库不自动排序或等待后面的物品。引用前一条时，可以读取它的数值、槽位和显式集合修改，但全局兼容性在最后才处理。

## 最小示例

把这段字典放到子 Mod 的物品配置中。请先确认来源 ID 存在，新 ID 没有被占用。

```json
{
  "light_variant": {
    "newId": "677eed5f2e040616bc7246b6",
    "itemTplToClone": "5447a9cd4bdc2dbd208b4567",
    "overrideProperties": { "Width": 5 },
    "modifyProperties": { "Weight": "round($value * 0.8, 3)" }
  },
  "second_variant": {
    "newId": "677eed5f2e040616bc7246b7",
    "itemTplToClone": "5447a9cd4bdc2dbd208b4567",
    "references": { "light": "677eed5f2e040616bc7246b6" },
    "modifyProperties": { "Weight": "($base.Weight + $light.Weight) / 2" }
  }
}
```

## 结构和集合示例

下例使用测试中的虚构 ID。来源含 mod_stock、mod_mount、弹膛、弹匣容弹槽和冲突列表。使用时替换成自己的模板和挂载点名称。

```json
{
  "demo": {
    "newId": "111111111111111111111112",
    "itemTplToClone": "111111111111111111111111",
    "references": {"other": "222222222222222222222222"},
    "modifySlots": {
      "Slots": {
        "remove": ["mod_mount"],
        "rename": {"mod_stock": "mod_stock_001"},
        "copy": [{"from": "$other.Slots[mod_mount]", "name": "mod_mount_001"}],
        "add": [
          {"_name": "mod_tactical", "_props": {"filters": [{"Filter": ["111111111111111111111111"]}]}}
        ],
        "override": {
          "mod_stock_001": {"_required": false},
          "mod_mount_001": {
            "Filter": {
              "override": [],
              "merge": ["$base.Slots[0].Filter"],
              "add": ["$other", "333333333333333333333333"],
              "remove": ["$base"]
            }
          }
        }
      },
      "Chambers": {"override": {"*": {"_required": false}}}
    },
    "overrideProperties": {
      "Weight": 0,
      "Chambers": "$other.Chambers",
      "WeaponAimSettings": {"Enable": false}
    },
    "modifyProperties": {
      "Weight": "round(($base.Weight + $other.Weight) / 2, 2)",
      "Width": "clamp($self.Weight + 1, 1, 4)",
      "Cartridges[*]._max_count": "floor($value * 1.5)",
      "Slots[mod_mount_001]._max_count": "$[222222222222222222222222].Weight"
    },
    "modifyArrays": {
      "Chambers[*]._props.filters[*].Filter": {"remove": ["$self"]},
      "ConflictingItems": {"override": "$base.ConflictingItems", "remove": ["$other.ConflictingItems"]}
    },
    "compatibility": {
      "inherit": [{"from": "$base", "collections": ["Chambers", "Slots"]}],
      "removeFrom": [{"item": "$other", "slots": ["mod_stock"]}],
      "addTo": [{"item": "$other", "slots": ["mod_mount"]}]
    }
  }
}
```

## 引用与属性路径

- 路径从物品的 `_props` 内部开始，用原始 JSON 大小写。支持 `Slots[0]`、`Slots[mod_scope]`、`Slots[mod_tactical*]`、`Chambers[*]`。下标从 0 开始。名称支持精确匹配或末尾星号。
- 按名称查找时，复制、删除、重命名、属性路径、过滤器和兼容性规则都使用槽位的完整 `_name`，区分大小写。`mod_scope` 和 `scope` 是两个独立名称，库不会自动添加或去掉 `mod_`。例如玩家装备槽直接写 `Holster`。重命名后使用新的完整名称。
- `Slots[mod_scope].Filter` 等价于 `Slots[mod_scope]._props.filters[0].Filter`。所有过滤器需显式写 `_props.filters[*].Filter`。容器还支持 `Grids[0].ExcludedFilter`。
- `$value` 表示当前数值，`$self` 是本次编辑的物品，`$base` 是原始来源。`$[24位ID]` 和 `$别名` 读取数据库中已注册的物品。别名以英文字母或下划线开头，不能使用 self、base、value。
- 无效引用、无匹配的属性路径和错误数据类型会中止本件物品的编辑并记录错误。数组中直接写入的 24 位十六进制 ID 是字面量，仅检查格式。需要验证物品存在时，用引用。

## 执行顺序

### 清空后再复制

省略整组替换时，`copy` 和 `add` 保留模板上已有的槽位。以下写法先清空 Slots，再复制一个槽位，最后设置新槽位的属性。此处的 $base 始终指向未经修改的来源模板。

```json
{
  "single_slot": {
    "newId": "111111111111111111111112",
    "itemTplToClone": "111111111111111111111111",
    "overrideProperties": {
      "Slots": []
    },
    "modifySlots": {
      "Slots": {
        "copy": [{"from": "$base.Slots[mod_stock]"}],
        "override": {
          "mod_stock": {
            "_required": false,
            "Filter": {"override": ["222222222222222222222222"]}
          }
        }
      }
    }
  }
}
```

整组替换只写在 `overrideProperties` 中。`Slots`、`Chambers`、`Cartridges` 都可填完整槽位数组、空数组或来源引用（如 `"$other.Chambers"`）。旧版 `copySlot`、`copySlots`、`addSlot`、`addSlots` 同样在整组替换后执行。不要用两种语法重复添加同一个槽位。

### 按名称修改槽位

`modifySlots.<集合>.override` 的键是结构调整后的槽位名，也可以用 `mod_scope*` 匹配前缀，或用 `*` 匹配全部。只改列出的字段，未列出的槽位及属性保留原值。改名请用 `rename`，不能改写 `_name`、`_id`、`_parent`。

- `_required`、`_mergeSlotWithChildren`、`_max_count` 等属性直接填值。已有的 `overrideProperties["Slots[mod_stock]._required"]` 路径仍然有效。
- `Filter` 只修改第一个过滤器的 ID 集合，保留 Shift 等其他字段。使用显式操作对象，例如 `"Filter": {"override": []}` 清空，`"Filter": {"add": ["$other"]}` 追加。这里不接受 `"Filter": []` 或直接填写引用。创建完整槽位时，原生 `_props.filters[].Filter` 仍填写 ID 数组。
- 其他过滤器可用 `"_props.filters[1].Filter": {"remove": ["$base"]}`，或在 `modifyArrays` 中写完整路径。两种入口共用集合处理逻辑。请把同一目标的操作写在一个对象里，重复命中同一属性或集合会报错。

### 注册期间

1. **配置和预检**。库在内存中把新旧语法合并为同一份计划。先在来源属性副本上验证路径、表达式、引用和 ID，避免校验失败时写入数据库。基础属性和整组替换在普通商品上架前可见。
2. **槽位结构**。Slots、Chambers、Cartridges 在整组替换后按 remove → rename → copy → add → 按名称 override 处理。rename 同时执行。copy 支持单个、前缀或整组，只有单个来源可指定 name。onConflict 默认 error，另可选 skip、replace。copy 内的 overrideProperties 从对应 Slot 开始。add 使用 SPT 原生字段名。
3. **属性与计算**。普通属性先覆盖，指定槽位的属性路径在结构调整后解析。现有嵌套对象逐成员覆盖，数组整体替换，0 和 false 都会写入，null 只用于可空字段。所有公式统一读取覆盖后的快照，其他公式的输出不会改变本次读取。多目标逐项计算，数值引用必须恰好匹配一个数值。C# 请使用派生类的 JsonObject 属性提供补丁。
4. **集合**。注册熟练度、预设后，依次写入 Chambers、Cartridges、其他 MongoId 集合，再处理 Buff、制作和额外货架，最后写入 ConflictingItems。每项只写一次。不同阶段中，后面的 $self 引用能看到前面阶段的结果。每个集合按 override → merge → add → remove 去重处理。override 支持数组或引用，其余操作使用字符串数组，可混合 ID、物品引用和集合引用。
5. **直接添加**。本地化后执行 compatibility.addTo 和玩家装备槽位添加。最后提交槽位 ID 和父级。后续注册的物品能立即读取这些修改。

### 全局回调

`FinalizeItems` 依次执行 compatibility.inherit、compatibility.removeFrom 和预设商品上架。inherit 将包含来源 ID 的匹配过滤器扩展至当前物品，conflicts 为 true 时还会继承其他物品对来源的冲突。collections 默认 ["Slots"]，slots 默认 ["*"]，规则匹配全部相应过滤器。

不会再次执行 modifyArrays 或槽位 override 里的 Filter 操作。比如先让 C 复制 A 的弹匣列表 [B]，再让 D 继承 B 的兼容性，最后 C 可用 [B, D]。modifyArrays.remove 只删除注册时的成员，若要在继承后排除 D，请在 D 的 compatibility.removeFrom 中指定 C 和目标槽位。

运算支持 `+ - * / %`、括号、正负号和 min、max、clamp、abs、round、floor、ceil、pow、sqrt。round 的第二个参数可选，取 0 至 15，半值向远离零的方向取整。以 double 运算，整数目标出现小数需显式取整。拒绝除零、非有限结果、溢出、超过 1024 字符或 32 层的表达式。不执行 C# 脚本。

## ID 与边界

物品和商人货架沿用原有重复检查。槽位 ID 取完整物品 ID、集合名、槽位名称和同名序号的 SHA-256 前 12 字节，以 24 位十六进制表示。不同名称调整顺序不会改变 ID，重命名会改变 ID。首次编辑时索引已有槽位，之后记录经本库注册的槽位，生成时检查与物品 ID 及已知槽位的冲突。其他 Mod 若绕过本库在建立索引之后写入槽位，这些新增槽位不在索引里。

本轮没有预设一致性检查。删除或重命名槽位后请同步检查预设 SlotId 和客户端模型挂载点。回归测试可在项目目录执行 `dotnet run --project tools/ItemEditChecks`。
