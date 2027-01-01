// Copyright (c) Millennium-Science-Technology-R-D-Inst. All rights reserved.
// Licensed under the MIT license.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using XamlControl = Microsoft.UI.Xaml.Controls.Control;

namespace Snap.Hutao.Remastered.UI.Xaml.Control.Theme;

/// <summary>A home card owns one Monochrom precision hairline surface button and one body without a clipping UserControl host.</summary>
[Microsoft.UI.Xaml.Markup.ContentProperty(Name = nameof(Body))]
public partial class MaterialCardButton : ContentControl
{
    private readonly Microsoft.UI.Xaml.Controls.Button cardButton = new();

    public static readonly DependencyProperty BodyProperty = DependencyProperty.Register(
        nameof(Body), typeof(UIElement), typeof(MaterialCardButton), new PropertyMetadata(null, OnBodyChanged));
    public static readonly DependencyProperty CommandProperty = DependencyProperty.Register(
        nameof(Command), typeof(ICommand), typeof(MaterialCardButton), new PropertyMetadata(null));
    public static readonly DependencyProperty CommandParameterProperty = DependencyProperty.Register(
        nameof(CommandParameter), typeof(object), typeof(MaterialCardButton), new PropertyMetadata(null));

    [WinRT.DynamicWindowsRuntimeCast(typeof(global::Microsoft.UI.Xaml.Controls.ControlTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(global::Microsoft.UI.Xaml.Style))]
    public MaterialCardButton()
    {
        DefaultStyleKey = typeof(ContentControl);
        Template = (ControlTemplate)Application.Current.Resources["HomeCardHostTemplate"];
        IsTabStop = false;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        cardButton.Style = (Style)Application.Current.Resources["NativeHomeCardButtonStyle"];
        cardButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        cardButton.VerticalAlignment = VerticalAlignment.Stretch;

        Mirror(cardButton, Microsoft.UI.Xaml.Controls.Button.CommandProperty, CommandProperty);
        Mirror(cardButton, Microsoft.UI.Xaml.Controls.Button.CommandParameterProperty, CommandParameterProperty);
        Mirror(cardButton, XamlControl.PaddingProperty, XamlControl.PaddingProperty);
        MirrorCallerForeground(cardButton);
        Mirror(cardButton, XamlControl.HorizontalContentAlignmentProperty, XamlControl.HorizontalContentAlignmentProperty);
        Mirror(cardButton, XamlControl.VerticalContentAlignmentProperty, XamlControl.VerticalContentAlignmentProperty);

        WeakReference<MaterialCardButton> weak = new(this);
        cardButton.RegisterPropertyChangedCallback(XamlControl.CornerRadiusProperty, (_, _) =>
        {
            if (weak.TryGetTarget(out MaterialCardButton? card)) card.SynchronizeSurfaceCorners();
        });
        SynchronizeSurfaceCorners();
        Content = cardButton;
    }

    public UIElement? Body
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(global::Microsoft.UI.Xaml.UIElement))]
        get => (UIElement?)GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }

    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }
    public object? CommandParameter { get => GetValue(CommandParameterProperty); set => SetValue(CommandParameterProperty, value); }

    private void Mirror(Microsoft.UI.Xaml.Controls.Button target, DependencyProperty targetProperty, DependencyProperty sourceProperty)
    {
        WeakReference<Microsoft.UI.Xaml.Controls.Button> weak = new(target);
        RegisterPropertyChangedCallback(sourceProperty, (sender, property) =>
        {
            if (weak.TryGetTarget(out Microsoft.UI.Xaml.Controls.Button? button)) button.SetValue(targetProperty, sender.GetValue(property));
        });
        target.SetValue(targetProperty, GetValue(sourceProperty));
    }

    private void MirrorCallerForeground(Microsoft.UI.Xaml.Controls.Button target)
    {
        WeakReference<Microsoft.UI.Xaml.Controls.Button> weak = new(target);
        RegisterPropertyChangedCallback(XamlControl.ForegroundProperty, (_, _) =>
        {
            if (weak.TryGetTarget(out Microsoft.UI.Xaml.Controls.Button? button)) ApplyForeground(button);
        });
        ApplyForeground(target);
    }

    private void ApplyForeground(Microsoft.UI.Xaml.Controls.Button target)
    {
        if (HasCallerForeground())
        {
            target.SetValue(XamlControl.ForegroundProperty, GetValue(XamlControl.ForegroundProperty));
            return;
        }

        target.ClearValue(XamlControl.ForegroundProperty);
    }

    private bool HasCallerForeground()
    {
        if (ReadLocalValue(XamlControl.ForegroundProperty) != DependencyProperty.UnsetValue) return true;

        for (Style? current = Style; current is not null; current = current.BasedOn)
        {
            foreach (SetterBase setter in current.Setters)
            {
                if (setter is Setter { Property: { } property } && property == XamlControl.ForegroundProperty) return true;
            }
        }

        return false;
    }

    private void SynchronizeSurfaceCorners()
    {
        CornerRadius = cardButton.CornerRadius;
    }

    private static void OnBodyChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        MaterialCardButton card = (MaterialCardButton)sender;
        card.cardButton.Content = args.NewValue;
    }
}
