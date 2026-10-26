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
// 下面两个由 C# 在每次推进前写入：cash=当前现金，loanUnlocked=是否问过loan(隐形解锁)
VAR cash = 0
VAR loanUnlocked = false
// 彩票(grocery)：由 C# 写入。canBuyLottery=已解锁且本月还没买；canCheckLottery=持票且已过购买月可对奖
VAR canBuyLottery = false
VAR canCheckLottery = false

EXTERNAL keywordCount(key)
EXTERNAL categoryCount(cat)
EXTERNAL majorId()
// 无返回值的"动作"外部函数：问过loan后隐形解锁还贷 / 一次性付清学贷(扣现金)
EXTERNAL markLoanUnlocked()
EXTERNAL payLoan()
EXTERNAL unlockInvestment()
// 医院看病：返回1=付得起(扣80，回100血减100疲劳)，0=钱不够(回50减50，医院特殊帮助)
EXTERNAL treatSickness()
// 彩票：buyLottery返回1=买到(扣20)/0=钱不够；checkLottery返回中奖金额(0=未中奖)
EXTERNAL buyLottery()
EXTERNAL checkLottery()
// 出行：library问过夜校后解锁"可去市中心"(写进TravelModel.CanVisitDowntown)
EXTERNAL unlockDowntown()

// ---- fallback(仅编辑器预览用，运行时被 C# 绑定覆盖) ----
=== function keywordCount(key) ===
~ return 0
=== function categoryCount(cat) ===
~ return 0
=== function majorId() ===
~ return 0
=== function markLoanUnlocked() ===
~ return
=== function payLoan() ===
~ return
=== function unlockInvestment() ===
~ return
=== function treatSickness() ===
~ return 0
=== function buyLottery() ===
~ return 0
=== function checkLottery() ===
~ return 0
=== function unlockDowntown() ===
~ return


// =====================================================================
// BANK
// =====================================================================
=== bank ===
Hello, how can I help you today?
-> bank_menu

= bank_menu
+   [Check loan]                     -> bank_loan
+   { loanUnlocked } [Pay the loan]  -> bank_pay_loan
+   { keywordCount("investment") >= 3 } [Open an investment account]     -> bank_invest
+   { keywordCount("investment") >= 10 } [Ask about the premium fund] -> bank_premium
+   [Just looking around]            -> bank_leave

= bank_loan
// 问过loan就隐形解锁"Pay the loan"选项(下次进bank_menu起出现)
~ markLoanUnlocked()
Your loan is {schoolDebt}.
+   [Wait, why do I have this much debt?] -> bank_loan_why
+   [Okay, thanks]                        -> bank_ask_more

= bank_loan_why
This is from your university tuition.
-> bank_ask_more

= bank_pay_loan
{ schoolDebt <= 0:
    Good news — you have no outstanding loan to pay.
    -> bank_ask_more
}
{ cash >= schoolDebt:
    ~ payLoan()
    Done. Your loan of {schoolDebt} has been paid off in full.
- else:
    You do not have that amount of money.
}
-> bank_ask_more

= bank_invest
// 真正开通投资账户(写进MoneyModel.UnlockInvestment，GameCondition.UnlockInvestment起开始成立)
~ unlockInvestment()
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
{ treatSickness():
    That will be 80. Here's your prescription — rest well, you should feel much better.
- else:
    You do not have enough money for the full prescription. The hospital gave you some special help this time. It will be better!
}
-> hospital_bye

= hospital_bye
Take care!
-> END


// =====================================================================
// GROCERY
// =====================================================================
=== grocery ===
Uhh?
-> grocery_menu

= grocery_menu
+   [Do you sell groceries?] -> grocery_yes
+   { canBuyLottery }   [Buy a lottery ticket (20)] -> grocery_lottery_buy
+   { canCheckLottery } [Check my lottery ticket]   -> grocery_lottery_check
+   [Never mind]             -> grocery_bye

= grocery_yes
Yeah, help yourself.
-> grocery_menu

= grocery_lottery_buy
{ buyLottery():
    One ticket, 20. Good luck! Come back next month to see if you won.
- else:
    You do not have enough money for a ticket.
}
-> grocery_menu

= grocery_lottery_check
~ temp prize = checkLottery()
{ prize > 0:
    Let's check... congratulations! You won {prize}!
- else:
    Let's check... ah, no luck this time. Better luck next month!
}
-> grocery_menu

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
// 问过夜校即解锁去市中心(GameCondition.CanVisitDowntown起成立)
~ unlockDowntown()
-> END

= library_bye
(You step back outside.)
-> END