using System;
using cfg.Data;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

// 1.请在菜单 编辑器扩展/Namespace Settings 里设置命名空间
// 2.命名空间更改后，生成代码之后，需要把逻辑代码文件（非 Designer）的命名空间手动更改
namespace QFramework.Example
{
	public partial class SystemDataItem : ViewController
	{
		public event Action<SystemDataConfig> OnClicked;
		public event Action<SystemDataConfig> OnFavouriteClicked;

		private SystemDataConfig _config;
		private Button _favouriteButton;
		private Color _favouriteOffColor; // 记住prefab里的原色，取消收藏时还原

		private static readonly Color FavouriteOnColor = Color.yellow;

		private void Awake()
		{
			// Button和本脚本同挂在prefab根上，直接取，不用Inspector连线
			GetComponent<Button>().onClick.AddListener(() =>
			{
				if (_config != null) OnClicked?.Invoke(_config);
			});

			// Favourite子按钮：自己在上层接住点击，不会误触根Button
			_favouriteButton = Favourite.GetComponent<Button>();
			_favouriteOffColor = _favouriteButton.image.color;
			_favouriteButton.onClick.AddListener(() =>
			{
				if (_config != null) OnFavouriteClicked?.Invoke(_config);
			});
		}

		public void Bind(SystemDataConfig config, int value, bool isFavourite, Sprite trend)
		{
			_config = config;
			Name.text = config.Name;
			Number.text = value.ToString();
			_favouriteButton.image.color = isFavourite ? FavouriteOnColor : _favouriteOffColor;

			// 趋势图没加载到时隐藏，避免显示白块
			Trend.sprite = trend;
			Trend.enabled = trend != null;
		}
	}
}
