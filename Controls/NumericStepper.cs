using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;

namespace SdCliAvaloniaAmd.Controls;

public class NumericStepper : TemplatedControl
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<NumericStepper, double>(nameof(Value), 0d, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> MinimumProperty =
        AvaloniaProperty.Register<NumericStepper, double>(nameof(Minimum), 0d);

    public static readonly StyledProperty<double> MaximumProperty =
        AvaloniaProperty.Register<NumericStepper, double>(nameof(Maximum), 100d);

    public static readonly StyledProperty<double> StepProperty =
        AvaloniaProperty.Register<NumericStepper, double>(nameof(Step), 1d);

    public static readonly StyledProperty<int> DecimalsProperty =
        AvaloniaProperty.Register<NumericStepper, int>(nameof(Decimals), 0);

    private TextBox? _textBox;
    private bool _updatingText;
    private bool _coercing;

    public double Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double Minimum
    {
        get => GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public double Maximum
    {
        get => GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public double Step
    {
        get => GetValue(StepProperty);
        set => SetValue(StepProperty, value);
    }

    public int Decimals
    {
        get => GetValue(DecimalsProperty);
        set => SetValue(DecimalsProperty, value);
    }

    static NumericStepper()
    {
        ValueProperty.Changed.AddClassHandler<NumericStepper>((stepper, _) => stepper.OnValueChanged());
        MinimumProperty.Changed.AddClassHandler<NumericStepper>((stepper, _) => stepper.OnRangeChanged());
        MaximumProperty.Changed.AddClassHandler<NumericStepper>((stepper, _) => stepper.OnRangeChanged());
        DecimalsProperty.Changed.AddClassHandler<NumericStepper>((stepper, _) => stepper.UpdateText());
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        if (_textBox is not null)
        {
            _textBox.TextChanged -= TextBox_TextChanged;
            _textBox.LostFocus -= TextBox_LostFocus;
            _textBox.KeyDown -= TextBox_KeyDown;
        }

        _textBox = e.NameScope.Find<TextBox>("PART_TextBox");
        if (_textBox is not null)
        {
            _textBox.TextChanged += TextBox_TextChanged;
            _textBox.LostFocus += TextBox_LostFocus;
            _textBox.KeyDown += TextBox_KeyDown;
        }

        if (e.NameScope.Find<Button>("PART_Up") is { } up)
            up.Click += (_, _) => ChangeValue(Step);

        if (e.NameScope.Find<Button>("PART_Down") is { } down)
            down.Click += (_, _) => ChangeValue(-Step);

        UpdateText(force: true);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (e.Delta.Y > 0)
            ChangeValue(Step);
        else if (e.Delta.Y < 0)
            ChangeValue(-Step);
        e.Handled = true;
    }

    private void ChangeValue(double delta)
    {
        Value += delta;
        UpdateText(force: true);
    }

    private void OnValueChanged()
    {
        if (_coercing)
            return;
        CoerceValue();
        UpdateText();
    }

    private void OnRangeChanged()
    {
        CoerceValue();
        UpdateText();
    }

    private void CoerceValue()
    {
        var value = Value;
        if (double.IsNaN(value))
            value = Minimum;

        var clamped = Math.Min(Maximum, Math.Max(Minimum, value));
        if (Math.Abs(clamped - value) < 0.0000001)
            return;

        _coercing = true;
        try
        {
            SetCurrentValue(ValueProperty, clamped);
        }
        finally
        {
            _coercing = false;
        }
    }

    private void TextBox_TextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_updatingText || _textBox is null)
            return;

        var raw = _textBox.Text?.Trim().Replace(',', '.') ?? "";
        if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
            Value = parsed;
    }

    private void TextBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        CommitText();
        e.Handled = true;
    }

    private void TextBox_LostFocus(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => CommitText();

    private void CommitText()
    {
        if (_textBox is null)
            return;

        var raw = _textBox.Text?.Trim().Replace(',', '.') ?? "";
        if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
            Value = parsed;
        else
            UpdateText(force: true);
    }

    private void UpdateText(bool force = false)
    {
        if (_updatingText || _textBox is null || (!force && _textBox.IsFocused))
            return;

        _updatingText = true;
        try
        {
            var format = Decimals > 0 ? "F" + Decimals.ToString(CultureInfo.InvariantCulture) : "0";
            _textBox.Text = Value.ToString(format, CultureInfo.InvariantCulture);
        }
        finally
        {
            _updatingText = false;
        }
    }
}
