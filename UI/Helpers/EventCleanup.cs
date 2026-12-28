using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

namespace leaftube.UI.Helpers;

// Collects how to unsubscribe everything a page, a list or a menu subscribed, and does it all when that part goes away.
internal sealed class EventCleanup
{
    private readonly List<Action> steps = [];

    public void Add(Action unsubscribe) => steps.Add(unsubscribe);

    public void Click(ButtonBase button, RoutedEventHandler clicked)
    {
        button.Click += clicked;
        Add(Unsubscribe);

        void Unsubscribe() => button.Click -= clicked;
    }

    public void Hover(UIElement element, PointerEventHandler entered, PointerEventHandler exited)
    {
        element.PointerEntered += entered;
        element.PointerExited += exited;
        Add(Unsubscribe);

        void Unsubscribe()
        {
            element.PointerEntered -= entered;
            element.PointerExited -= exited;
        }
    }

    // The newest first, because it can depend on the ones before it. Can be filled again afterwards.
    public void Run()
    {
        var unsubscribes = steps.ToArray();
        steps.Clear();
        for (var index = unsubscribes.Length - 1; index >= 0; index--) unsubscribes[index]();
    }
}
