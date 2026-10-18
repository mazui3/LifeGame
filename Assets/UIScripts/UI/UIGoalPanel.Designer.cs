using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:5c6ab081-378e-43d5-8af7-b72b9029a94d
	public partial class UIGoalPanel
	{
		public const string Name = "UIGoalPanel";
		
		[SerializeField]
		public TMPro.TextMeshProUGUI GoalExplanationText;
		[SerializeField]
		public TMPro.TextMeshProUGUI TheGoalText;
		[SerializeField]
		public RectTransform GoalForSelect;
		[SerializeField]
		public UnityEngine.UI.Button BackBtn;
		
		private UIGoalPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			GoalExplanationText = null;
			TheGoalText = null;
			GoalForSelect = null;
			BackBtn = null;
			
			mData = null;
		}
		
		public UIGoalPanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		UIGoalPanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new UIGoalPanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
