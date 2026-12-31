using System.IO;
using UnityEngine;

namespace Boxsand
{
    internal static class GameStorage
    {
        // Unity includes Product Name in the desktop data path. Keep an existing
        // library together, including Surface saves, without moving user files.
        internal static string Root { get; } = Resolve(Application.persistentDataPath);

        internal static string Resolve(string current)
        {
#if UNITY_STANDALONE || UNITY_EDITOR
            string parent=Path.GetDirectoryName(current);
            if(!string.IsNullOrEmpty(parent)){
#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
                string legacy=Path.Combine(parent,Application.companyName+".boxsand");
#else
                string legacy=Path.Combine(parent,"boxsand");
#endif
                if(Directory.Exists(legacy))return legacy;
            }
#endif
            return current;
        }
    }
}
