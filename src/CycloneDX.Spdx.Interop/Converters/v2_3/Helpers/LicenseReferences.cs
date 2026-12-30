// This file is part of CycloneDX Library for .NET
//
// Licensed under the Apache License, Version 2.0 (the “License”);
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
// http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an “AS IS” BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
//
// SPDX-License-Identifier: Apache-2.0
// Copyright (c) OWASP Foundation. All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Headers;
using System.Text;
using CycloneDX.Models;
using CycloneDX.Spdx.Models.v2_3;

namespace CycloneDX.Spdx.Interop.Helpers
{
    internal static class LicenseReferences
    {
        private static readonly char[] Separators = { ' ', '\t', '\r', '\n', '(', ')' };

        // Match whole local identifiers. A DocumentRef-X:LicenseRef-Y token
        // belongs to a different SPDX document.
        private static IEnumerable<string> LocalIds(string expression)
        {
            if (expression == null || !expression.Contains("LicenseRef-")) { yield break; }
            foreach (var token in expression.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
            {
                if (token.StartsWith("LicenseRef-", StringComparison.Ordinal) && token.Length > "LicenseRef-".Length)
                {
                    yield return token;
                }
            }
        }

        internal static string Text(AttachedText attachment, string id)
        {
            if (attachment?.Encoding != "base64" || attachment.Content == null) { return attachment?.Content; }
            var charset = "utf-8";
            if (!string.IsNullOrEmpty(attachment.ContentType))
            {
                if (!MediaTypeHeaderValue.TryParse(attachment.ContentType, out var mediaType)
                    || mediaType.Parameters.Any(p => p.Name.StartsWith("charset*", StringComparison.OrdinalIgnoreCase))
                    || mediaType.Parameters.Count(p => p.Name.Equals("charset", StringComparison.OrdinalIgnoreCase)) > 1)
                {
                    throw new InvalidOperationException($"Cannot determine charset for {id} from {attachment.ContentType}.");
                }
                charset = mediaType.CharSet?.Trim('"') ?? charset;
            }
            try
            {
                var encoding = Encoding.GetEncoding(charset, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
                return encoding.GetString(Convert.FromBase64String(attachment.Content));
            }
            catch (Exception error) when (error is ArgumentException || error is NotSupportedException || error is FormatException)
            {
                throw new InvalidOperationException($"Cannot decode license text for {id} using {charset}.", error);
            }
        }

        internal static LicenseChoice ToLicenseChoice(string expression, Dictionary<string, ExtractedLicensingInfo> definitions)
        {
            var choice = new LicenseChoice { Expression = expression };
            if (definitions == null) { return choice; }
            foreach (var id in LocalIds(expression).Distinct())
            {
                if (!definitions.TryGetValue(id, out var info) || info.ExtractedText == null) { continue; }
                if (choice.ExpressionDetails == null) { choice.ExpressionDetails = new List<ExpressionDetail>(); }
                choice.ExpressionDetails.Add(new ExpressionDetail
                {
                    LicenseIdentifier = id,
                    // Plain XML character data normalizes CR and CRLF.
                    Text = new AttachedText { Encoding = "base64", Content = info.ExtractedText.Base64Encode() },
                    Url = info.SeeAlsos?.FirstOrDefault(),
                });
            }
            return choice;
        }

        // Collect declared references before allocating IDs for anonymous
        // evidence. A later component may already own the next numeric ID.
        internal static Dictionary<string, ExtractedLicensingInfo> Collect(SpdxDocument doc, IEnumerable<Component> components)
        {
            var definitions = new Dictionary<string, ExtractedLicensingInfo>(StringComparer.Ordinal);
            if (doc.HasExtractedLicensingInfos != null)
            {
                foreach (var info in doc.HasExtractedLicensingInfos)
                {
                    if (info?.LicenseId != null) { Add(definitions, info); }
                }
            }

            foreach (var component in components)
            {
                var package = SpdxDocumentHelpers.IsSpdxPackageSupportedComponentType(component);
                if (!package && component.Type != Component.Classification.File) { continue; }
                if (component.Properties != null)
                {
                    foreach (var property in component.Properties)
                    {
                        if (property.Name == PropertyTaxonomy.LICENSE_CONCLUDED ||
                            (package && property.Name == PropertyTaxonomy.LICENSE_DECLARED))
                        {
                            Reserve(definitions, LocalIds(property.Value));
                        }
                    }
                }

                if (!package || component.Licenses?.Count != 1) { continue; }
                var choice = component.Licenses[0];
                if (choice.Expression == null || !choice.Expression.Contains("LicenseRef-")) { continue; }
                var ids = new HashSet<string>(LocalIds(choice.Expression), StringComparer.Ordinal);
                Reserve(definitions, ids);
                if (choice.ExpressionDetails == null) { continue; }
                foreach (var detail in choice.ExpressionDetails)
                {
                    if (detail == null || !ids.Contains(detail.LicenseIdentifier)) { continue; }
                    Add(definitions, new ExtractedLicensingInfo
                    {
                        LicenseId = detail.LicenseIdentifier,
                        ExtractedText = Text(detail.Text, detail.LicenseIdentifier),
                        SeeAlsos = detail.Url == null ? null : new List<string> { detail.Url },
                    });
                }
            }

            // A URL alone cannot supply SPDX's required extractedText.
            var resolved = definitions.Values.Where(info => info.ExtractedText != null).ToList();
            doc.HasExtractedLicensingInfos = resolved.Count == 0 ? null : resolved;
            return definitions;
        }

        private static void Reserve(Dictionary<string, ExtractedLicensingInfo> definitions, IEnumerable<string> ids)
        {
            foreach (var id in ids)
            {
                if (!definitions.ContainsKey(id))
                {
                    definitions.Add(id, new ExtractedLicensingInfo { LicenseId = id });
                }
            }
        }

        private static void Add(Dictionary<string, ExtractedLicensingInfo> definitions, ExtractedLicensingInfo info)
        {
            if (!definitions.TryGetValue(info.LicenseId, out var existing))
            {
                definitions.Add(info.LicenseId, info);
                return;
            }
            if (existing.ExtractedText == null) { existing.ExtractedText = info.ExtractedText; }
            if (info.ExtractedText != null && existing.ExtractedText != info.ExtractedText)
            {
                throw new InvalidOperationException($"Conflicting license text for {info.LicenseId}.");
            }
            if (info.SeeAlsos == null) { return; }
            foreach (var url in info.SeeAlsos) { AddUrl(existing, url); }
        }

        internal static void AddUrl(ExtractedLicensingInfo definition, string url)
        {
            // A relative CycloneDX URL has no base in the target document.
            if (!Uri.IsWellFormedUriString(url, UriKind.Absolute)) { return; }
            if (definition.SeeAlsos == null) { definition.SeeAlsos = new List<string>(); }
            if (!definition.SeeAlsos.Contains(url)) { definition.SeeAlsos.Add(url); }
        }

        internal static bool SameName(string original, string name)
        {
            // XML folds CR and CRLF into LF in character data.
            return original == name || original?.Replace("\r\n", "\n").Replace('\r', '\n') == name;
        }
    }
}
