namespace UnDeta.App.Controls;

/// <summary>説明の「ⓘ」ボタン。BindingContext は <see cref="UnDeta.Core.ViewModels.InfoBubbleViewModel"/>。開閉は Core のコマンドに任せる。</summary>
public partial class InfoButton : Grid
{
	public InfoButton()
	{
		InitializeComponent();
	}
}
