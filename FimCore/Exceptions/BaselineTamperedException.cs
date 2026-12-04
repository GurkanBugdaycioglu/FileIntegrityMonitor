using System;

namespace FimCore.Exceptions
{
    public class BaselineTamperedException : Exception
    {
        public BaselineTamperedException(string message) : base(message) { }
    }
}