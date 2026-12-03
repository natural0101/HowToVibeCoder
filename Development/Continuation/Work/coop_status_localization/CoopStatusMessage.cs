using System;
using System.Globalization;
using HowToVibeCoder.Core;

namespace HowToVibeCoder.Coop
{
    /// <summary>A display message resolved in the current language, without changing transport state.</summary>
    internal readonly struct CoopStatusMessage
    {
        private readonly string _ru;
        private readonly string _en;
        private readonly string _zh;
        private readonly object[] _args;

        public CoopStatusMessage(string ru, string en, string zh, params object[] args)
        {
            _ru = ru;
            _en = en;
            _zh = zh;
            _args = args;
        }

        public string Text
        {
            get
            {
                if (_ru == null) return string.Empty;
                string template = LocalizationDB.T(_ru, _en, _zh);
                return _args == null || _args.Length == 0 ? template
                    : string.Format(CultureInfo.InvariantCulture, template, _args);
            }
        }
    }
}
