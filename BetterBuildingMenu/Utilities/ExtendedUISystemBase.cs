using BetterBuildingMenu.Domain;

using Colossal.UI.Binding;
using Game.UI;

using System;

namespace BetterBuildingMenu.Utilities
{
#nullable enable
    public abstract partial class ExtendedUISystemBase : UISystemBase
    {
        // Each binding's flush is its own stage: one that throws is logged once and costs only
        // itself, where before it stopped the other bindings and the game's own flush every frame.
        private readonly FrameStages _bindingFlushes = new((key, ex) =>
            Mod.Log.Error(ex, $"Flushing binding {key} failed; it is skipped until it recovers"));

        protected override void OnUpdate()
        {
            _bindingFlushes.RunAll();

            base.OnUpdate();
        }

        public ValueBindingHelper<T> CreateBinding<T>(string key, T initialValue)
        {
            var helper = new ValueBindingHelper<T>(new(Mod.Id, key, initialValue, new BindingWriter<T?>()));

            AddBinding(helper.Binding);

            _bindingFlushes.Add(key, helper.ForceUpdate);

            return helper;
        }

        public ValueBindingHelper<T> CreateBinding<T>(string key, string setterKey, T initialValue, Action<T>? updateCallBack = null)
        {
            var helper = new ValueBindingHelper<T>(new(Mod.Id, key, initialValue, new BindingWriter<T?>()), updateCallBack);
            var trigger = new TriggerBinding<T>(Mod.Id, setterKey, helper.UpdateCallback, ValueReaders.Create<T>());

            AddBinding(helper.Binding);
            AddBinding(trigger);

            _bindingFlushes.Add(key, helper.ForceUpdate);

            return helper;
        }

        public TriggerBinding CreateTrigger(string key, Action action)
        {
            var binding = new TriggerBinding(Mod.Id, key, action);

            AddBinding(binding);

            return binding;
        }

        public TriggerBinding<T1> CreateTrigger<T1>(string key, Action<T1> action)
        {
            var binding = new TriggerBinding<T1>(Mod.Id, key, action, ValueReaders.Create<T1>());

            AddBinding(binding);

            return binding;
        }

        public TriggerBinding<T1, T2> CreateTrigger<T1, T2>(string key, Action<T1, T2> action)
        {
            var binding = new TriggerBinding<T1, T2>(Mod.Id, key, action, ValueReaders.Create<T1>(), ValueReaders.Create<T2>());

            AddBinding(binding);

            return binding;
        }

        public TriggerBinding<T1, T2, T3> CreateTrigger<T1, T2, T3>(string key, Action<T1, T2, T3> action)
        {
            var binding = new TriggerBinding<T1, T2, T3>(Mod.Id, key, action, ValueReaders.Create<T1>(), ValueReaders.Create<T2>(), ValueReaders.Create<T3>());

            AddBinding(binding);

            return binding;
        }

        public TriggerBinding<T1, T2, T3, T4> CreateTrigger<T1, T2, T3, T4>(string key, Action<T1, T2, T3, T4> action)
        {
            var binding = new TriggerBinding<T1, T2, T3, T4>(Mod.Id, key, action, ValueReaders.Create<T1>(), ValueReaders.Create<T2>(), ValueReaders.Create<T3>(), ValueReaders.Create<T4>());

            AddBinding(binding);

            return binding;
        }
    }

    public class ValueBindingHelper<T> : IBindingValue<T>
    {
        private readonly Action<T>? _updateCallBack;
        private T? valueToUpdate;
        private bool dirty;

        public ValueBinding<T?> Binding { get; }

        public T? Value
        {
            get => dirty ? valueToUpdate : Binding.value;
            set
            {
                dirty = true;
                valueToUpdate = value;
            }
        }

        public ValueBindingHelper(ValueBinding<T?> binding, Action<T>? updateCallBack = null)
        {
            Binding = binding;
            _updateCallBack = updateCallBack;
        }

        public void ForceUpdate()
        {
            if (dirty)
            {
                Binding.Update(valueToUpdate);

                dirty = false;
            }
        }

        public void UpdateCallback(T value)
        {
            Value = value;

            _updateCallBack?.Invoke(value);
        }

        public static implicit operator T?(ValueBindingHelper<T> helper)
        {
            return helper.Value;
        }
    }

    /// <summary>The game's own writer for <typeparamref name="T"/>, which writes a null as null.</summary>
    /// <remarks>
    /// The game's writers write the null and then throw, and a throw in a binding's flush skips it
    /// until it recovers; a binding of ours that is briefly null should read as null in the UI. An
    /// array's elements get the same treatment. Every type the mod binds is one the game writes:
    /// primitives, strings, arrays and records that write themselves. An enum is not, so bind its
    /// int or its name.
    /// </remarks>
    public sealed class BindingWriter<T> : IWriter<T>
    {
        private static readonly IWriter<T> Inner = Create();

        private static IWriter<T> Create()
        {
            var type = typeof(T);

            if (!type.IsArray)
            {
                return ValueWriters.Create<T>();
            }

            var element = type.GetElementType()!;

            return (IWriter<T>)Activator.CreateInstance(
                typeof(ArrayWriter<>).MakeGenericType(element),
                Activator.CreateInstance(typeof(BindingWriter<>).MakeGenericType(element)),
                false);
        }

        public void Write(IJsonWriter writer, T value)
        {
            if (value is null)
            {
                writer.WriteNull();
                return;
            }

            Inner.Write(writer, value);
        }
    }
#nullable disable
}
