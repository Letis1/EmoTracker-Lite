using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EmoTracker.Core
{
    class ExplicitCreationAttribute : System.Attribute
    {
    }

    public abstract class ObservableSingleton<T> : ObservableObject where T : class, new()
    {
        private static readonly bool mbExplicit = Attribute.IsDefined(typeof(T), typeof(ExplicitCreationAttribute));
        private static T mInstance;

        public static T Instance
        {
            get
            {
                if (!mbExplicit)
                {
                    if (mInstance == null)
                        mInstance = new T();
                }

                return mInstance;
            }

            set
            {
                mInstance = value;
            }
        }

        public static T CreateInstance()
        {
            if (Instance == null)
                Instance = new T();

            return Instance;
        }
    }
}
