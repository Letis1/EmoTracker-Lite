using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EmoTracker.Core
{
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = true)]
    public class DependentPropertyAttribute : Attribute
    {
        public string Property { get; private set; }

        public DependentPropertyAttribute(string property)
        {
            Property = property;
        }
    }
}
