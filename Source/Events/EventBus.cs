using System;
using System.Collections.Generic;

namespace ZCraft.Source.Events;

/// <summary>
/// Маркер для событий. События должны быть struct, чтобы не аллоцировать.
/// </summary>
public interface IGameEvent { }

/// <summary>
/// Шина событий с регистрацией типов и числовыми ID.
/// 
/// Использование:
///   EventBus.Register<MeleeAttackEvent>();               // один раз при старте
///   EventBus.Subscribe<MeleeAttackEvent>(OnMeleeAttack);  // подписка
///   EventBus.Publish(new MeleeAttackEvent(...));          // публикация
///   EventBus.Unsubscribe<MeleeAttackEvent>(OnMeleeAttack);// отписка
/// </summary>
public static class EventBus
{
    // Type -> ID (для регистрации и публикации по типу)
    private static readonly Dictionary<Type, ushort> _typeToId = new();
    // ID -> Type (для десериализации из сети)
    private static readonly Dictionary<ushort, Type> _idToType = new();

    // ID -> массив подписчиков
    private static readonly Dictionary<ushort, Action<IGameEvent>[]> _handlers = new();

    private static ushort _nextId = 1;

    // ---------------------------------------------------------------
    //  Регистрация
    // ---------------------------------------------------------------

    public static ushort Register<T>() where T : struct, IGameEvent
    {
        Type type = typeof(T);
        if (_typeToId.TryGetValue(type, out ushort existing))
            return existing;

        ushort id = _nextId++;
        _typeToId[type] = id;
        _idToType[id] = type;
        _handlers[id] = Array.Empty<Action<IGameEvent>>();
        return id;
    }

    public static bool TryGetId<T>(out ushort id) where T : struct, IGameEvent
        => _typeToId.TryGetValue(typeof(T), out id);

    public static bool TryGetType(ushort id, out Type type)
        => _idToType.TryGetValue(id, out type);

    // ---------------------------------------------------------------
    //  Подписка / отписка
    // ---------------------------------------------------------------

    public static void Subscribe<T>(Action<T> handler) where T : struct, IGameEvent
    {
        if (!_typeToId.TryGetValue(typeof(T), out ushort id))
            throw new InvalidOperationException($"Событие {typeof(T)} не зарегистрировано. Вызови EventBus.Register<{typeof(T).Name}>()");

        // Оборачиваем в Action<IGameEvent>, чтобы хранить в одном массиве
        Action<IGameEvent> wrapper = e => handler((T)e);

        ref var arr = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrNullRef(_handlers, id);
        // Проще: через TryGetValue + пересоздание массива (подписка — не горячий путь)
        if (_handlers.TryGetValue(id, out var current))
        {
            var newArr = new Action<IGameEvent>[current.Length + 1];
            Array.Copy(current, newArr, current.Length);
            newArr[current.Length] = wrapper;
            _handlers[id] = newArr;
        }
        else
        {
            _handlers[id] = new[] { wrapper };
        }
    }

    public static void Unsubscribe<T>(Action<T> handler) where T : struct, IGameEvent
    {
        if (!_typeToId.TryGetValue(typeof(T), out ushort id)) return;
        if (!_handlers.TryGetValue(id, out var current)) return;

        // Находим и удаляем (сравнение делегатов по Target/Method — дорого, но отписка редкая)
        int index = -1;
        for (int i = 0; i < current.Length; i++)
        {
            if (current[i].Target is Action<T> a && a == handler)
            {
                index = i;
                break;
            }
        }

        if (index < 0) return;

        if (current.Length == 1)
        {
            _handlers[id] = Array.Empty<Action<IGameEvent>>();
            return;
        }

        var newArr = new Action<IGameEvent>[current.Length - 1];
        Array.Copy(current, 0, newArr, 0, index);
        Array.Copy(current, index + 1, newArr, index, current.Length - index - 1);
        _handlers[id] = newArr;
    }

    // ---------------------------------------------------------------
    //  Публикация
    // ---------------------------------------------------------------

    public static void Publish<T>(in T evt) where T : struct, IGameEvent
    {
        if (!_typeToId.TryGetValue(typeof(T), out ushort id)) return;
        if (!_handlers.TryGetValue(id, out var arr) || arr.Length == 0) return;

        // Без аллокаций: проходим по массиву
        for (int i = 0; i < arr.Length; i++)
            arr[i](evt);
    }

    // ---------------------------------------------------------------
    //  Сетевая сериализация (опционально)
    // ---------------------------------------------------------------

    /// <summary>
    /// Возвращает ID типа события для сети (2 байта).
    /// </summary>
    public static ushort GetId<T>() where T : struct, IGameEvent
    {
        if (!_typeToId.TryGetValue(typeof(T), out ushort id))
            throw new InvalidOperationException($"Событие {typeof(T)} не зарегистрировано");
        return id;
    }

    public static void Clear()
    {
        _typeToId.Clear();
        _idToType.Clear();
        _handlers.Clear();
        _nextId = 1;
    }
}