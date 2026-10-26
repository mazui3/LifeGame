using System.Collections;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

public class MoneyModel : DataModels
{
    public BindableProperty<int> CashAmount = new BindableProperty<int>();
    public BindableProperty<int> Stock = new BindableProperty<int>();      // 股票市值
    public BindableProperty<int> Fund = new BindableProperty<int>();       // 基金市值
    public BindableProperty<int> RealEstate = new BindableProperty<int>(); // 房产估值

    // 学贷是否已一次性付清：付清后schoolDebt(TuitionDebt变量)恒按0算，见MoneySystem
    public bool LoanPaid;

    // 银行投资账户是否已开通：玩家在bank走完bank_invest后置true，供GameCondition.UnlockInvestment判定
    public bool UnlockInvestment;

    public const string SearchCashAmountKey = "CashAmount";
    public const string StockKey = "MoneyModel_Stock";
    public const string FundKey = "MoneyModel_Fund";
    public const string RealEstateKey = "MoneyModel_RealEstate";
    public const string LoanPaidKey = "MoneyModel_LoanPaid";
    public const string UnlockInvestmentKey = "MoneyModel_UnlockInvestment";

    // 总资产：Wealth类条件比对的就是这个。以后加新财富种类记得一起加进来
    public int TotalWealth => CashAmount.Value + Stock.Value + Fund.Value + RealEstate.Value;

    protected override void OnDataModelInit()
    {
        CashAmount.Value = ES3.Load(SearchCashAmountKey, 0);
        Stock.Value = ES3.Load(StockKey, 0);
        Fund.Value = ES3.Load(FundKey, 0);
        RealEstate.Value = ES3.Load(RealEstateKey, 0);
        LoanPaid = ES3.Load(LoanPaidKey, false);
        UnlockInvestment = ES3.Load(UnlockInvestmentKey, false);
    }

    public override void Save()
    {
        ES3.Save(SearchCashAmountKey, CashAmount.Value);
        ES3.Save(StockKey, Stock.Value);
        ES3.Save(FundKey, Fund.Value);
        ES3.Save(RealEstateKey, RealEstate.Value);
        ES3.Save(LoanPaidKey, LoanPaid);
        ES3.Save(UnlockInvestmentKey, UnlockInvestment);
    }
}
