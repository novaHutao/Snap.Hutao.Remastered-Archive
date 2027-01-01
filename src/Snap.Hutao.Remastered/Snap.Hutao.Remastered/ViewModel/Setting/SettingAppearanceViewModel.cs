// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Snap.Hutao.Remastered.Factory.Picker;

using Snap.Hutao.Remastered.Model;
using Snap.Hutao.Remastered.Service;
using Snap.Hutao.Remastered.Service.BackgroundImage;
using Snap.Hutao.Remastered.Service.BackgroundMediaPlayer;
using Snap.Hutao.Remastered.UI.Xaml.Control.Theme.Monochrom;
using Snap.Hutao.Remastered.UI.Xaml.Media.Backdrop;

namespace Snap.Hutao.Remastered.ViewModel.Setting;

[BindableCustomPropertyProvider]
[Service(ServiceLifetime.Scoped)]
public sealed partial class SettingAppearanceViewModel : Abstraction.ViewModel
{
    [GeneratedConstructor]
    public partial SettingAppearanceViewModel(IServiceProvider serviceProvider);

    public partial CultureOptions CultureOptions { get; }

    public partial AppOptions AppOptions { get; }

    public partial BackgroundImageOptions BackgroundImageOptions { get; }

    public partial IMessenger Messenger { get; }

    public bool IsBackdropSelectionEnabled => true;

    [ObservableProperty]
    public partial NameValue<MonoFinishPreset>? SelectedMonoFinishPreset { get; set; }

    public bool IsMonoWallpaperSurfaceBlendEnabled
    {
        get => AppOptions.MonoWallpaperSurfaceBlend.Value;
        set
        {
            if (AppOptions.MonoWallpaperSurfaceBlend.Value == value) return;
            AppOptions.MonoWallpaperSurfaceBlend.Value = value;
            OnPropertyChanged();
        }
    }

    public double MonoWallpaperCardOpacity
    {
        get => Math.Clamp((double)AppOptions.MonoWallpaperCardOpacity.Value, MonoColorEngine.MinWallpaperCardOpacity, MonoColorEngine.MaxWallpaperCardOpacity);
        set
        {
            float clamped = (float)Math.Round(Math.Clamp(double.IsFinite(value) ? value : MonoColorEngine.DefaultWallpaperCardOpacity, MonoColorEngine.MinWallpaperCardOpacity, MonoColorEngine.MaxWallpaperCardOpacity), 2);
            if (Math.Abs(AppOptions.MonoWallpaperCardOpacity.Value - clamped) < 0.001f) return;
            AppOptions.MonoWallpaperCardOpacity.Value = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(MonoWallpaperCardOpacityFormatted));
        }
    }

    public string MonoWallpaperCardOpacityFormatted => $"{Math.Round(MonoWallpaperCardOpacity * 100):0}%";

    public bool IsCustomBackgroundImageSelected => AppOptions.BackgroundImageType.Value is BackgroundImageType.LocalFolder;

    partial void PostConstruct(IServiceProvider serviceProvider)
    {
        SelectedMonoFinishPreset = AppOptions.MonoFinishPresets.FirstOrDefault(finish => finish.Value == AppOptions.MonoFinishPreset.Value) ?? AppOptions.MonoFinishPresets[0];
        AppOptions.MonoFinishPreset.PropertyChanged += OnMonoFinishPresetChanged;
        AppOptions.MonoWallpaperSurfaceBlend.PropertyChanged += OnMonoWallpaperBlendChanged;
        AppOptions.MonoWallpaperCardOpacity.PropertyChanged += OnMonoWallpaperCardOpacityChanged;
        AppOptions.BackdropType.PropertyChanged += OnBackdropTypeChanged;
        AppOptions.ElementTheme.PropertyChanged += OnElementThemeChanged;
    }

    partial void OnSelectedMonoFinishPresetChanged(NameValue<MonoFinishPreset>? value)
    {
        if (value is null || AppOptions.MonoFinishPreset.Value == value.Value) return;
        AppOptions.MonoFinishPreset.Value = value.Value;
    }

    private void OnMonoFinishPresetChanged(object? sender, PropertyChangedEventArgs args)
    {
        SelectedMonoFinishPreset = AppOptions.MonoFinishPresets.FirstOrDefault(finish => finish.Value == AppOptions.MonoFinishPreset.Value) ?? AppOptions.MonoFinishPresets[0];
    }

    private void OnMonoWallpaperBlendChanged(object? sender, PropertyChangedEventArgs args)
    {
        OnPropertyChanged(nameof(IsMonoWallpaperSurfaceBlendEnabled));
    }

    private void OnMonoWallpaperCardOpacityChanged(object? sender, PropertyChangedEventArgs args)
    {
        OnPropertyChanged(nameof(MonoWallpaperCardOpacity));
        OnPropertyChanged(nameof(MonoWallpaperCardOpacityFormatted));
    }

    private void OnBackdropTypeChanged(object? sender, PropertyChangedEventArgs args)
    {
        SelectedBackdropType = AppOptions.BackdropTypes.Single(backdrop => backdrop.Value == AppOptions.BackdropType.Value);
    }

    private void OnElementThemeChanged(object? sender, PropertyChangedEventArgs args)
    {
        SelectedElementTheme = AppOptions.LazyElementThemes.Value.Single(theme => theme.Value == AppOptions.ElementTheme.Value);
    }

    public override void Dispose()
    {
        AppOptions.MonoFinishPreset.PropertyChanged -= OnMonoFinishPresetChanged;
        AppOptions.MonoWallpaperSurfaceBlend.PropertyChanged -= OnMonoWallpaperBlendChanged;
        AppOptions.MonoWallpaperCardOpacity.PropertyChanged -= OnMonoWallpaperCardOpacityChanged;
        AppOptions.BackdropType.PropertyChanged -= OnBackdropTypeChanged;
        AppOptions.ElementTheme.PropertyChanged -= OnElementThemeChanged;
        base.Dispose();
    }

    // TODO: Replace with IObservableProperty
    public NameValue<BackgroundMediaType>? SelectedBackgroundMediaType
    {
        get => field ??= Selection.Initialize(AppOptions.BackgroundMediaTypes, AppOptions.BackgroundMediaType.Value);
        set
        {
            if (SetProperty(ref field, value) && value is not null)
            {
                AppOptions.BackgroundMediaType.Value = value.Value;
                Messenger.Send(new Snap.Hutao.Remastered.Service.BackgroundMediaPlayer.Message.BackgroundMediaOptionsChangedMessage());
            }
        }
    }

    public string? BackgroundMediaPath
    {
        get => AppOptions.BackgroundMediaPath.Value;
        set
        {
            if (AppOptions.BackgroundMediaPath.Value == value)
            {
                return;
            }

            AppOptions.BackgroundMediaPath.Value = value ?? string.Empty;
            OnPropertyChanged();
            Messenger.Send(new Snap.Hutao.Remastered.Service.BackgroundMediaPlayer.Message.BackgroundMediaOptionsChangedMessage());
        }
    }

    public bool IsLooping
    {
        get => AppOptions.IsBackgroundMediaLooping.Value;
        set
        {
            if (AppOptions.IsBackgroundMediaLooping.Value == value) return;
            AppOptions.IsBackgroundMediaLooping.Value = value;
            OnPropertyChanged();
            Messenger.Send(new Snap.Hutao.Remastered.Service.BackgroundMediaPlayer.Message.BackgroundMediaOptionsChangedMessage());
        }
    }

    public bool IsMuted
    {
        get => AppOptions.IsBackgroundMediaMuted.Value;
        set
        {
            if (AppOptions.IsBackgroundMediaMuted.Value == value) return;
            AppOptions.IsBackgroundMediaMuted.Value = value;
            OnPropertyChanged();
            Messenger.Send(new Snap.Hutao.Remastered.Service.BackgroundMediaPlayer.Message.BackgroundMediaOptionsChangedMessage());
        }
    }

    [Command("SetBackgroundMediaFolderCommand")]
    private async Task SetBackgroundMediaFolderAsync()
    {
        ValueResult<bool, string?> result = FileSystemPickerInteraction.PickFolder(SH.ViewPageSettingBackgroundVideoPickFolderTitle);
        if (result.TryGetValue(out string? path))
        {
            await TaskContext.SwitchToMainThreadAsync();
            AppOptions.BackgroundMediaPath.Value = path;
            OnPropertyChanged(nameof(BackgroundMediaPath));
            Messenger.Send(new Snap.Hutao.Remastered.Service.BackgroundMediaPlayer.Message.BackgroundMediaOptionsChangedMessage());
        }
    }

    [Command("ResetBackgroundMediaFolderCommand")]
    private void ResetBackgroundMediaFolder()
    {
        AppOptions.BackgroundMediaPath.Value = string.Empty;
        OnPropertyChanged(nameof(BackgroundMediaPath));
        Messenger.Send(new Snap.Hutao.Remastered.Service.BackgroundMediaPlayer.Message.BackgroundMediaOptionsChangedMessage());
    }

    public partial IFileSystemPickerInteraction FileSystemPickerInteraction { get; }

    public partial ITaskContext TaskContext { get; }

    // TODO: Replace with IObservableProperty
    public NameCultureInfoValue? SelectedCulture
    {
        get => field ??= Selection.Initialize(CultureOptions.Cultures, CultureOptions.CurrentCulture.Value);
        set
        {
            if (SetProperty(ref field, value) && value is not null)
            {
                if (!Equals(CultureOptions.CurrentCulture.Value, value.Value))
                {
                    CultureOptions.CurrentCulture.Value = value.Value;
                    AppInstance.Restart(string.Empty);
                }
            }
        }
    }

    // TODO: Replace with IObservableProperty
    public NameValue<DayOfWeek>? SelectedFirstDayOfWeek
    {
        get => field ??= CultureOptions.DayOfWeeks.FirstOrDefault(d => d.Value == CultureOptions.FirstDayOfWeek.Value);
        set
        {
            if (SetProperty(ref field, value) && value is not null)
            {
                CultureOptions.FirstDayOfWeek.Value = value.Value;
            }
        }
    }

    // TODO: Replace with IObservableProperty
    public NameValue<BackdropType>? SelectedBackdropType
    {
        get => field ??= AppOptions.BackdropTypes.Single(t => t.Value == AppOptions.BackdropType.Value);
        set
        {
            if (!IsBackdropSelectionEnabled && value?.Value is not BackdropType.None)
            {
                return;
            }

            if (SetProperty(ref field, value) && value is not null)
            {
                AppOptions.BackdropType.Value = value.Value;
            }
        }
    }

    // TODO: Replace with IObservableProperty
    public NameValue<ElementTheme>? SelectedElementTheme
    {
        get => field ??= AppOptions.LazyElementThemes.Value.Single(t => t.Value == AppOptions.ElementTheme.Value);
        set
        {
            if (SetProperty(ref field, value) && value is not null)
            {
                AppOptions.ElementTheme.Value = value.Value;
            }
        }
    }

    // TODO: Replace with IObservableProperty
    public NameValue<BackgroundImageType>? SelectedBackgroundImageType
    {
        get => field ??= AppOptions.BackgroundImageTypes.FirstOrDefault(t => t.Value == AppOptions.BackgroundImageType.Value)
            ?? AppOptions.BackgroundImageTypes.FirstOrDefault(t => t.Value == BackgroundImageType.HutaoOfficialLauncher)
            ?? AppOptions.BackgroundImageTypes[0];
        set
        {
            if (SetProperty(ref field, value) && value is not null)
            {
                AppOptions.BackgroundImageType.Value = value.Value;
                OnPropertyChanged(nameof(IsCustomBackgroundImageSelected));
            }
        }
    }

    // TODO: Replace with IObservableProperty
    public NameValue<LastWindowCloseBehavior>? SelectedLastWindowCloseBehavior
    {
        get => field ??= AppOptions.LastWindowCloseBehaviors.Single(t => t.Value == AppOptions.LastWindowCloseBehavior.Value);
        set
        {
            if (SetProperty(ref field, value) && value is not null)
            {
                AppOptions.LastWindowCloseBehavior.Value = value.Value;
            }
        }
    }

    [Command("SetBackgroundImageFileCommand")]
    private async Task SetBackgroundImageFileAsync()
    {
        ValueResult<bool, Core.IO.ValueFile> result = FileSystemPickerInteraction.PickFile(
            SH.ViewPageSettingBackgroundImageCustomFolderHeader,
            null,
            "Image",
            "*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif");
        if (result.TryGetValue(out Core.IO.ValueFile file))
        {
            await TaskContext.SwitchToMainThreadAsync();
            AppOptions.BackgroundImagePath.Value = file;
            if (AppOptions.BackgroundImageType.Value is not BackgroundImageType.LocalFolder)
            {
                SelectedBackgroundImageType = AppOptions.BackgroundImageTypes.First(t => t.Value == BackgroundImageType.LocalFolder);
            }
        }
    }

    [Command("SetBackgroundImageFolderCommand")]
    private async Task SetBackgroundImageFolderAsync()
    {
        ValueResult<bool, string?> result = FileSystemPickerInteraction.PickFolder(SH.ViewPageSettingBackgroundImagePickFolderTitle);
        if (result.TryGetValue(out string? path))
        {
            await TaskContext.SwitchToMainThreadAsync();
            AppOptions.BackgroundImagePath.Value = path;
            if (AppOptions.BackgroundImageType.Value is not BackgroundImageType.LocalFolder)
            {
                SelectedBackgroundImageType = AppOptions.BackgroundImageTypes.First(t => t.Value == BackgroundImageType.LocalFolder);
            }
        }
    }

    [Command("ResetBackgroundImageFolderCommand")]
    private void ResetBackgroundImageFolder()
    {
        AppOptions.BackgroundImagePath.Value = string.Empty;
    }
}
