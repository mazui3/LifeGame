using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:f7c377db-9f9e-46ee-ad3f-fb2c35edfd6a
	public partial class UIMonthlySummaryPanel
	{
		public const string Name = "UIMonthlySummaryPanel";
		
		[SerializeField]
		public TMPro.TextMeshProUGUI SummaryContent;
		[SerializeField]
		public UnityEngine.UI.Button ConfirmThisMonth;
		
		private UIMonthlySummaryPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			SummaryContent = null;
			ConfirmThisMonth = null;
			
			mData = null;
		}
		
		public UIMonthlySummaryPanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		UIMonthlySummaryPanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new UIMonthlySummaryPanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
