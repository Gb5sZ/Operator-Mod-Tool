// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Globalization;

namespace OperatorModTool
{
    /// Portugues no Windows em portugues; ingles em qualquer outro idioma.
    public static class Lingua
    {
        public static readonly bool Pt = (Environment.GetEnvironmentVariable("OMT_LINGUA") ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) == "pt";
        public static string T(string pt, string en) { return Pt ? pt : en; }
    }
}
