namespace Unimetry.Internal
{
    internal static class EventAttributes
    {
        public const int MaxCount = 8;
        private const int MaxKeyLength = 256;
        private const int MaxValueLength = 4096;

        private static readonly object Gate = new object();
        private static readonly EventTag[] Items = new EventTag[MaxCount];
        private static int count;
        private static int version;

        /// <summary>
        /// Bumps whenever the common attribute set changes. Hot paths cache UTF-8 encodings against this.
        /// </summary>
        public static int Version => version;

        public static void Set(string key, string value)
        {
            if (!TryPrepareKey(ref key))
            {
                return;
            }

            if (value == null)
            {
                Remove(key);
                return;
            }

            Set(EventTag.FromString(key, Bound(value)));
        }

        public static void Set(string key, bool value)
        {
            if (!TryPrepareKey(ref key))
            {
                return;
            }

            Set(EventTag.FromBool(key, value));
        }

        public static void Set(string key, int value)
        {
            if (!TryPrepareKey(ref key))
            {
                return;
            }

            Set(EventTag.FromInt(key, value));
        }

        public static void Set(string key, long value)
        {
            if (!TryPrepareKey(ref key))
            {
                return;
            }

            Set(EventTag.FromLong(key, value));
        }

        public static void Set(string key, double value)
        {
            if (!TryPrepareKey(ref key))
            {
                return;
            }

            Set(EventTag.FromDouble(key, value));
        }

        public static void Remove(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            lock (Gate)
            {
                for (var index = 0; index < count; index++)
                {
                    if (!string.Equals(Items[index].Key, key, System.StringComparison.Ordinal))
                    {
                        continue;
                    }

                    for (var shift = index; shift < count - 1; shift++)
                    {
                        Items[shift] = Items[shift + 1];
                    }

                    count--;
                    Items[count] = default;
                    version++;
                    return;
                }
            }
        }

        public static void Clear()
        {
            lock (Gate)
            {
                for (var index = 0; index < count; index++)
                {
                    Items[index] = default;
                }

                count = 0;
                version++;
            }
        }

        /// <summary>
        /// Copies every common tag into <paramref name="destination"/> starting at index 0.
        /// Returns how many were written.
        /// </summary>
        public static int CopyAll(EventTag[] destination)
        {
            if (destination == null || destination.Length == 0)
            {
                return 0;
            }

            lock (Gate)
            {
                var copied = count < destination.Length ? count : destination.Length;
                for (var index = 0; index < copied; index++)
                {
                    destination[index] = Items[index];
                }

                return copied;
            }
        }

        public static void Apply(ref EventRecord slot, int explicitCount)
        {
            if (slot.CommonTags == null)
            {
                return;
            }

            lock (Gate)
            {
                var copied = 0;
                for (var index = 0; index < count && copied < slot.CommonTags.Length; index++)
                {
                    if (ContainsKey(slot.Tags, explicitCount, Items[index].Key))
                    {
                        continue;
                    }

                    slot.CommonTags[copied] = Items[index];
                    copied++;
                }

                slot.CommonTagCount = copied;
            }
        }

        /// <summary>
        /// Copies common tags that are not already present in <paramref name="destination"/>
        /// starting at <paramref name="offset"/>. Returns how many were written.
        /// </summary>
        public static int CopyMissing(EventTag[] destination, int offset, int capacity)
        {
            if (destination == null || capacity <= 0 || offset < 0 || offset >= destination.Length)
            {
                return 0;
            }

            if (capacity > destination.Length - offset)
            {
                capacity = destination.Length - offset;
            }

            lock (Gate)
            {
                var copied = 0;
                for (var index = 0; index < count && copied < capacity; index++)
                {
                    if (ContainsKey(destination, offset, Items[index].Key))
                    {
                        continue;
                    }

                    destination[offset + copied] = Items[index];
                    copied++;
                }

                return copied;
            }
        }

        private static void Set(EventTag tag)
        {
            lock (Gate)
            {
                for (var index = 0; index < count; index++)
                {
                    if (!string.Equals(Items[index].Key, tag.Key, System.StringComparison.Ordinal))
                    {
                        continue;
                    }

                    Items[index] = tag;
                    version++;
                    return;
                }

                if (count >= Items.Length)
                {
                    return;
                }

                Items[count] = tag;
                count++;
                version++;
            }
        }

        private static bool TryPrepareKey(ref string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            if (key.Length > MaxKeyLength)
            {
                key = key.Substring(0, MaxKeyLength);
            }

            return true;
        }

        private static string Bound(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            if (value.Length <= MaxValueLength)
            {
                return value;
            }

            return value.Substring(0, MaxValueLength);
        }

        private static bool ContainsKey(EventTag[] tags, int count, string key)
        {
            if (tags == null || string.IsNullOrEmpty(key))
            {
                return false;
            }

            if (count > tags.Length)
            {
                count = tags.Length;
            }

            for (var index = 0; index < count; index++)
            {
                if (string.Equals(tags[index].Key, key, System.StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
