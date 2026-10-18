using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:72d36c39-f8a7-423b-ad2d-ae7853002601
	public partial class UIBuildingPanel
	{
		public const string Name = "UIBuildingPanel";
		
		[SerializeField]
		public UnityEngine.UI.Image Background;
		[SerializeField]
		public RectTransform Messages;
		[SerializeField]
		public RectTransform Options;
		[SerializeField]
		public UnityEngine.UI.Button SendButton;
		[SerializeField]
		public UnityEngine.UI.Button BackBtn;
		
		private UIBuildingPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			Background = null;
			Messages = null;
			Options = null;
			SendButton = null;
			BackBtn = null;
			
			mData = null;
		}
		
		public UIBuildingPanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		UIBuildingPanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new UIBuildingPanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
