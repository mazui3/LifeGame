using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:b3b6510e-9db0-4f65-a5d6-0c4cd30b466e
	public partial class UIPlotPanel
	{
		public const string Name = "UIPlotPanel";
		
		[SerializeField]
		public UnityEngine.UI.Image BackgroundImage;
		[SerializeField]
		public TMPro.TextMeshProUGUI PlotText;
		[SerializeField]
		public UnityEngine.UI.Button NextButton;
		
		private UIPlotPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			BackgroundImage = null;
			PlotText = null;
			NextButton = null;
			
			mData = null;
		}
		
		public UIPlotPanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		UIPlotPanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new UIPlotPanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
