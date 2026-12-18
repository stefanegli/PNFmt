// Copyright (c) 2026 by Stefan Egli.All rights reserved

namespace PNFmt
{
    using System;
    using System.Collections.Generic;
    using System.Xml.Linq;

    internal static class ProjectStructure
    {
        public static readonly HashSet<string> KnownTopLevelElements =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Choose",
                "Import",
                "ImportGroup",
                "ItemDefinitionGroup",
                "ItemGroup",
                "ProjectExtensions",
                "PropertyGroup",
                "Sdk",
                "Target",
                "UsingTask",
            };

        // Assignments to one property or metadata name must stay in source
        // order. Detect that before collecting nodes and scanning references.
        public static bool HasMultipleAssignmentNames(XElement parent)
        {
            string first = null;
            foreach (var element in parent.Elements())
            {
                first ??= element.Name.LocalName;
                if (!StringComparer.OrdinalIgnoreCase.Equals(first, element.Name.LocalName))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
