#if UNITY_EDITOR || DEV_BUILD
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.General;

namespace Game.Gameplay
{
    public sealed class CheatEventCatalog : IInitializable
    {
        private static readonly MethodInfo PublishMethod = typeof(EventBus).GetMethod(nameof(EventBus.Publish));

        public IReadOnlyList<CheatEventEntry> Entries => _entries;

        private readonly List<CheatEventEntry> _entries = new();
        private readonly Dictionary<Type, MethodInfo> _publishMethods = new();
        private readonly EventBus _eventBus;
        private readonly CedarLogger _logger;

        public CheatEventCatalog(EventBus eventBus, CedarLogger logger)
        {
            _eventBus = eventBus;
            _logger = logger;
        }

        public void Initialize()
        {
            _entries.Clear();

            foreach (var eventType in FindEventTypes().OrderBy(type => type.Name))
                _entries.Add(CreateEntry(eventType));

            _logger.Info(LogTag.Cheats, $"Found {_entries.Count} game event types.");
        }

        public bool Publish(CheatEventEntry entry, GameContext gameContext)
        {
            if (!entry.IsSupported)
            {
                _logger.Fail(LogTag.Cheats, $"Cannot publish {entry.Name}. {entry.UnsupportedReason}.");
                return false;
            }

            if (entry.NeedsGameContext && gameContext == null)
            {
                _logger.Fail(LogTag.Cheats, $"Cannot publish {entry.Name}. No game is running.");
                return false;
            }

            try
            {
                var gameEvent = CreateEvent(entry, gameContext);

                if (!_publishMethods.TryGetValue(entry.EventType, out var publishMethod))
                {
                    publishMethod = PublishMethod.MakeGenericMethod(entry.EventType);
                    _publishMethods[entry.EventType] = publishMethod;
                }

                _logger.Info(LogTag.Cheats, $"Publishing {entry.Name}...");
                publishMethod.Invoke(_eventBus, new[] { gameEvent });
                _logger.Success(LogTag.Cheats, $"{entry.Name} published.");
                return true;
            }
            catch (Exception e)
            {
                // Reflection wraps the exception of a subscriber
                var cause = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                _logger.Fail(LogTag.Cheats, $"Failed to publish {entry.Name}. Exception: {cause}");
                return false;
            }
        }

        private static IEnumerable<Type> FindEventTypes()
        {
            var eventInterface = typeof(IGameEvent);

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException e)
                {
                    types = e.Types.Where(type => type != null).ToArray();
                }

                foreach (var type in types)
                {
                    if (type.IsAbstract || type.IsInterface || type.ContainsGenericParameters)
                        continue;

                    if (eventInterface.IsAssignableFrom(type))
                        yield return type;
                }
            }
        }

        private static CheatEventEntry CreateEntry(Type eventType)
        {
            if (eventType.IsValueType)
                return new CheatEventEntry(eventType, null, false, null);

            var constructors = eventType.GetConstructors(BindingFlags.Instance | BindingFlags.Public);
            var constructor = constructors
                .Where(c => c.GetParameters().All(p => p.ParameterType == typeof(GameContext)))
                .OrderBy(c => c.GetParameters().Length)
                .FirstOrDefault();

            if (constructor != null)
                return new CheatEventEntry(eventType, constructor, constructor.GetParameters().Length > 0, null);

            var signature = constructors.Length == 0
                ? "no public constructor"
                : string.Join(", ", constructors[0].GetParameters().Select(p => p.ParameterType.Name));

            return new CheatEventEntry(eventType, null, false, $"Unsupported constructor ({signature})");
        }

        private static object CreateEvent(CheatEventEntry entry, GameContext gameContext)
        {
            if (entry.Constructor == null)
                return Activator.CreateInstance(entry.EventType);

            var parameterCount = entry.Constructor.GetParameters().Length;
            var arguments = new object[parameterCount];
            for (var i = 0; i < parameterCount; i++)
                arguments[i] = gameContext;

            return entry.Constructor.Invoke(arguments);
        }
    }
}
#endif
