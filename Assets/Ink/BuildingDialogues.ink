// =====================================================================
// BuildingDialogues.ink  —  建筑内"手机聊天"对话脚本 (起步模板，可随意改)
//
// 约定：
//  - 每个建筑 = 一个 knot，knot 名 == TbBuildingInteraction.Name
//    (当前：bank / hospital / grocery / library)。进门时 C# 侧
//    UIBuildingPanel 会 story.ChoosePathString(name) 跳到对应 knot。
//  - Continue() 产出的每一行 = 对方(地点)说的话 → 左侧气泡。
//  - 选项用【全中括号】写：+ [文本] —— 选中后 ink 不会把文本回显到正文，
//    我方气泡由 C# 用 choice.text 单独生成 → 右侧气泡。
//  - 主菜单用 sticky 选项(+)，这样"回到问候重新给选项"时它们会再次出现；
//    一次性的子问答用 once-only(*)。
//  - {schoolDebt} 等变量在进入/每次推进前由 C# 从游戏数值写入。
//  - keywordCount/categoryCount/majorId 是 C# 绑定的外部函数，用来做
//    条件选项(例：读了够多某关键词才出现隐藏选项)。下方的 fallback 函数
//    只为在 Unity 的 Ink Player 里单独预览时不报"未绑定"，运行时会被 C# 覆盖。
// =====================================================================

VAR schoolDebt = 0

EXTERNAL keywordCount(key)
EXTERNAL categoryCount(cat)
EXTERNAL majorId()

// ---- fallback(仅编辑器预览用，运行时被 C# 绑定覆盖) ----
=== function keywordCount(key) ===
~ return 0
=== function categoryCount(cat) ===
~ return 0
=== function majorId() ===
~ return 0


// =====================================================================
// BANK
// =====================================================================
=== bank ===
Hello, how can I help you today?
-> bank_menu

= bank_menu
+   [Check loan]                     -> bank_loan
+   [Open an investment account]     -> bank_invest
+   { keywordCount("investment") >= 3 } [Ask about the premium fund] -> bank_premium
+   [Just looking around]            -> bank_leave

= bank_loan
Your loan is {schoolDebt}.
+   [Wait, why do I have this much debt?] -> bank_loan_why
+   [Okay, thanks]                        -> bank_ask_more

= bank_loan_why
This is from your university tuition.
-> bank_ask_more

= bank_invest
I've opened a basic investment account for you.
-> bank_ask_more

= bank_premium
Our premium fund has a higher minimum deposit, but the returns are excellent.
-> bank_ask_more

= bank_ask_more
Is there anything else I can help you with?
-> bank_menu

= bank_leave
Alright, have a nice day!
-> END


// =====================================================================
// HOSPITAL
// =====================================================================
=== hospital ===
Do you need help?
-> hospital_menu

= hospital_menu
+   [I'm not feeling well] -> hospital_sick
+   [Just a checkup]       -> hospital_bye

= hospital_sick
Please take a seat, the doctor will see you shortly.
-> hospital_bye

= hospital_bye
Take care!
-> END


// =====================================================================
// GROCERY
// =====================================================================
=== grocery ===
Uhh?
+   [Do you sell groceries?] -> grocery_yes
+   [Never mind]             -> grocery_bye

= grocery_yes
Yeah, help yourself.
-> grocery_bye

= grocery_bye
...
-> END


// =====================================================================
// LIBRARY
// =====================================================================
=== library ===
(The library is quiet.)
+   [Ask about night schools] -> library_study
+   [Browse the shelves] -> library_browse
+   [Leave]              -> library_bye

= library_browse
You find a few interesting books.
-> library_bye

= library_study
Oh! You are interested in programs or continuing education?
Unfortunately we do not provide them here. But nearby university offers night schools!
Hold on, let me give you a flyer with address.
You can go to the city centre to visit!
-> END

= library_bye
(You step back outside.)
-> END