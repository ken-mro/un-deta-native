namespace UnDeta.App.Controls;

/// <summary>
/// 「まとめて記録」中だけ、カレンダーのマスのグリッドの上に重ねる透明な面。指を置いた・動かした・離した位置
/// （この面の左上を原点とする、デバイスに依存しない単位）を知らせるだけで、どのマスかの判断と記録は Core
/// （CalendarLabels・CalendarViewModel）が行う。
/// なぞっている間はページの ScrollView がスクロールしないよう、Android では親にタッチの横取りを禁じ、
/// iOS では触れた時点で認識するジェスチャーで ScrollView のパンより先に取る。
/// 読み上げの対象外（読み上げ中のダブルタップは下のマスのボタンに届き、同じように記録・解除する）。
/// </summary>
public sealed class CalendarPaintSurface : ContentView
{
	public CalendarPaintSurface()
	{
		BackgroundColor = Colors.Transparent;
		AutomationProperties.SetIsInAccessibleTree(this, false);
		HandlerChanging += OnHandlerChanging;
		HandlerChanged += OnHandlerChanged;
	}

	/// <summary>指を置いた。</summary>
	public event EventHandler<Point>? StrokeStarted;

	/// <summary>指を動かした。</summary>
	public event EventHandler<Point>? StrokeMoved;

	/// <summary>指を離した・取り消された。</summary>
	public event EventHandler? StrokeEnded;

	private void RaiseStarted(Point point) => StrokeStarted?.Invoke(this, point);

	private void RaiseMoved(Point point) => StrokeMoved?.Invoke(this, point);

	private void RaiseEnded() => StrokeEnded?.Invoke(this, EventArgs.Empty);

#if ANDROID
	private Android.Views.View? _platformView;

	private void OnHandlerChanged(object? sender, EventArgs e)
	{
		if (Handler?.PlatformView is Android.Views.View view)
		{
			_platformView = view;
			view.Touch += OnTouch;
		}
	}

	private void OnHandlerChanging(object? sender, HandlerChangingEventArgs e)
	{
		if (_platformView is not null)
		{
			_platformView.Touch -= OnTouch;
			_platformView = null;
		}
	}

	private void OnTouch(object? sender, Android.Views.View.TouchEventArgs e)
	{
		if (_platformView is not { } view || e.Event is not { } ev)
		{
			e.Handled = false;
			return;
		}

		var density = view.Context?.Resources?.DisplayMetrics?.Density ?? 1f;
		var point = new Point(ev.GetX() / density, ev.GetY() / density);
		switch (ev.ActionMasked)
		{
			case Android.Views.MotionEventActions.Down:
				// ページの ScrollView（と祖先すべて）に、このなぞりを横取りさせない
				view.Parent?.RequestDisallowInterceptTouchEvent(true);
				RaiseStarted(point);
				break;
			case Android.Views.MotionEventActions.Move:
				RaiseMoved(point);
				break;
			case Android.Views.MotionEventActions.Up:
			case Android.Views.MotionEventActions.Cancel:
				view.Parent?.RequestDisallowInterceptTouchEvent(false);
				RaiseEnded();
				break;
		}
		e.Handled = true;
	}
#elif IOS
	private UIKit.UIView? _platformView;
	private PaintGestureRecognizer? _recognizer;

	private void OnHandlerChanged(object? sender, EventArgs e)
	{
		if (Handler?.PlatformView is UIKit.UIView view)
		{
			_platformView = view;
			_recognizer = new PaintGestureRecognizer(this);
			view.AddGestureRecognizer(_recognizer);
		}
	}

	private void OnHandlerChanging(object? sender, HandlerChangingEventArgs e)
	{
		if (_platformView is not null && _recognizer is not null)
		{
			_platformView.RemoveGestureRecognizer(_recognizer);
		}
		_platformView = null;
		_recognizer = null;
	}

	/// <summary>
	/// 触れた時点で Began になる連続ジェスチャー。先に認識するので、ScrollView のパン（動いてから認識する）は失敗し、
	/// なぞっている間はスクロールしない。
	/// </summary>
	private sealed class PaintGestureRecognizer : UIKit.UIGestureRecognizer
	{
		private readonly WeakReference<CalendarPaintSurface> _owner;

		public PaintGestureRecognizer(CalendarPaintSurface owner)
		{
			_owner = new WeakReference<CalendarPaintSurface>(owner);
			CancelsTouchesInView = false;
		}

		public override void TouchesBegan(Foundation.NSSet touches, UIKit.UIEvent evt)
		{
			base.TouchesBegan(touches, evt);
			State = UIKit.UIGestureRecognizerState.Began;
			if (_owner.TryGetTarget(out var owner) && Location(touches) is { } point)
			{
				owner.RaiseStarted(point);
			}
		}

		public override void TouchesMoved(Foundation.NSSet touches, UIKit.UIEvent evt)
		{
			base.TouchesMoved(touches, evt);
			State = UIKit.UIGestureRecognizerState.Changed;
			if (_owner.TryGetTarget(out var owner) && Location(touches) is { } point)
			{
				owner.RaiseMoved(point);
			}
		}

		public override void TouchesEnded(Foundation.NSSet touches, UIKit.UIEvent evt)
		{
			base.TouchesEnded(touches, evt);
			State = UIKit.UIGestureRecognizerState.Ended;
			if (_owner.TryGetTarget(out var owner))
			{
				owner.RaiseEnded();
			}
		}

		public override void TouchesCancelled(Foundation.NSSet touches, UIKit.UIEvent evt)
		{
			base.TouchesCancelled(touches, evt);
			State = UIKit.UIGestureRecognizerState.Cancelled;
			if (_owner.TryGetTarget(out var owner))
			{
				owner.RaiseEnded();
			}
		}

		private Point? Location(Foundation.NSSet touches)
		{
			if (touches.AnyObject is not UIKit.UITouch touch || View is null)
			{
				return null;
			}

			var p = touch.LocationInView(View);
			return new Point(p.X, p.Y);
		}
	}
#else
	private void OnHandlerChanged(object? sender, EventArgs e)
	{
	}

	private void OnHandlerChanging(object? sender, HandlerChangingEventArgs e)
	{
	}
#endif
}
