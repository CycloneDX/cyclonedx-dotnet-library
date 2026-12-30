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
using System.IO;
using Xunit;
using Snapshooter;
using Snapshooter.Xunit;
using CycloneDX.Models;
using CycloneDX.Spdx.Serialization;
using System.Reflection.Metadata;

namespace CycloneDX.Spdx.Interop.Tests
{
    public class ConverterTests
    {
        [Fact]
        public void NativeExpressionDetailsResolveLocalReferences()
        {
            var bom = CycloneDX.Json.Serializer.Deserialize("""
                {
                  "bomFormat": "CycloneDX", "specVersion": "1.7",
                  "components": [
                    { "type": "library", "name": "first", "licenses": [{
                      "expression": "LicenseRef-Example",
                      "expressionDetails": [
                        { "licenseIdentifier": "LicenseRef-Example", "text": {"content": "Notice"}, "url": "https://example.org/a" }
                      ]
                    }] },
                    { "type": "library", "name": "second", "licenses": [{
                      "expression": "(LicenseRef-Example AND MIT) OR LicenseRef-More",
                      "expressionDetails": [
                        { "licenseIdentifier": "LicenseRef-Example", "text": {"content": "Notice"}, "url": "https://example.org/a" },
                        { "licenseIdentifier": "LicenseRef-Example", "url": "https://example.org/b" },
                        { "licenseIdentifier": "LicenseRef-Example", "url": "licenses/custom.txt" },
                        { "licenseIdentifier": "LicenseRef-Example", "url": "/licenses/custom.txt" },
                        { "licenseIdentifier": "LicenseRef-Example", "url": "file:///licenses/NOTICE" },
                        { "licenseIdentifier": "MIT", "text": {"content": "Standard"} },
                        { "licenseIdentifier": "LicenseRef-More", "text": {"encoding": "base64", "contentType": "text/plain; charset=iso-8859-1", "content": "Q2Fm6Q=="},
                          "url": "https://example.org/notice" }
                      ]
                    }] }
                  ]
                }
                """);

            var result = bom.ToSpdx();
            var returned = JsonSerializer.Deserialize(JsonSerializer.Serialize(result));
            Assert.Equal("LicenseRef-Example", returned.Packages[0].LicenseDeclared);
            Assert.Equal(2, returned.HasExtractedLicensingInfos?.Count);
            var first = Assert.Single(returned.HasExtractedLicensingInfos, i => i.LicenseId == returned.Packages[0].LicenseDeclared);
            Assert.Equal("Notice", first.ExtractedText);
            Assert.Equal(new[] { "https://example.org/a", "https://example.org/b", "file:///licenses/NOTICE" }, first.SeeAlsos);
            var second = Assert.Single(returned.HasExtractedLicensingInfos, i => i.LicenseId == "LicenseRef-More");
            Assert.Equal("Café", second.ExtractedText);
            Assert.Equal("https://example.org/notice", Assert.Single(second.SeeAlsos));
        }

        [Fact]
        public void DeclaredExpressionCarriesItsOwnLicenseText()
        {
            var source = JsonSerializer.Deserialize("""
                {
                  "spdxVersion": "SPDX-2.3",
                  "hasExtractedLicensingInfos": [
                    { "licenseId": "LicenseRef-A", "extractedText": "Another license" },
                    { "licenseId": "LicenseRef-AB", "extractedText": "Original notice" }
                  ],
                  "packages": [ { "name": "example", "licenseDeclared": "(MIT AND LicenseRef-AB) OR LicenseRef-AB" } ]
                }
                """);
            var wire = CycloneDX.Json.Serializer.Serialize(source.ToCycloneDX());
            var bom = CycloneDX.Json.Serializer.Deserialize(wire);
            var detail = Assert.Single(bom.Components[0].Licenses[0].ExpressionDetails);
            Assert.Equal("LicenseRef-AB", detail.LicenseIdentifier);
            Assert.Equal("base64", detail.Text.Encoding);
            Assert.Equal("Original notice", System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(detail.Text.Content)));
            Assert.Equal(2, bom.ToSpdx().HasExtractedLicensingInfos.Count);
        }

        [Fact]
        public void LicenseTextKeepsItsLineEndingsInXml()
        {
            var source = JsonSerializer.Deserialize("""
                {
                  "spdxVersion": "SPDX-2.3",
                  "hasExtractedLicensingInfos": [
                    { "licenseId": "LicenseRef-A", "extractedText": "One\r\nTwo\rThree\nFour" }
                  ],
                  "packages": [ { "name": "example", "licenseDeclared": "LicenseRef-A" } ]
                }
                """);
            var wire = CycloneDX.Xml.Serializer.Serialize(source.ToCycloneDX());
            var result = CycloneDX.Xml.Serializer.Deserialize(wire).ToSpdx();
            Assert.Equal("One\r\nTwo\rThree\nFour", Assert.Single(result.HasExtractedLicensingInfos).ExtractedText);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void AnonymousEvidenceCannotSupplyTheTextForAnUnresolvedReference(bool urlOnly)
        {
            var bom = CycloneDX.Json.Serializer.Deserialize("""
                {
                  "bomFormat": "CycloneDX", "specVersion": "1.7",
                  "components": [
                    { "type": "library", "name": "first", "evidence": {
                        "licenses": [{ "license": { "name": "Other", "text": { "content": "Unrelated" } } }]
                    }},
                    { "type": "library", "name": "second", "licenses": [{
                      "expression": "LicenseRef-1",
                      "expressionDetails": [{ "licenseIdentifier": "LicenseRef-1", "url": "https://example.org/terms" }]
                    }] }
                  ]
                }
                """);

            if (!urlOnly) { bom.Components[1].Licenses[0].ExpressionDetails = null; }
            var result = bom.ToSpdx();
            var evidence = Assert.Single(result.HasExtractedLicensingInfos);
            Assert.Equal("Unrelated", evidence.ExtractedText);
            Assert.NotEqual(result.Packages[1].LicenseDeclared, evidence.LicenseId);
        }

        [Theory]
        [InlineData("library", "spdx:license-declared")]
        [InlineData("library", "spdx:license-concluded")]
        [InlineData("file", "spdx:license-concluded")]
        public void PreserveReferencesCarriedByProperties(string type, string property)
        {
            var bom = CycloneDX.Json.Serializer.Deserialize($$$"""
                {
                  "bomFormat": "CycloneDX", "specVersion": "1.7",
                  "components": [
                    { "type": "library", "name": "first", "evidence": {
                      "licenses": [{ "license": { "name": "Other", "text": { "content": "Unrelated" } } }]
                    }},
                    { "type": "{{{type}}}", "name": "second",
                      "properties": [{ "name": "{{{property}}}", "value": "MIT AND LicenseRef-1" }] }
                  ]
                }
                """);
            var result = bom.ToSpdx();
            Assert.NotEqual("LicenseRef-1", Assert.Single(result.HasExtractedLicensingInfos).LicenseId);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void UnchangedEvidenceKeepsItsIdAfterSerialization(bool xml)
        {
            var source = JsonSerializer.Deserialize("""
                {
                  "spdxVersion": "SPDX-2.3",
                  "hasExtractedLicensingInfos": [
                    { "licenseId": "LicenseRef-A", "name": "Custom\r\nName", "extractedText": "Original" }
                  ],
                  "packages": [ {
                    "name": "example",
                    "licenseDeclared": "LicenseRef-A",
                    "licenseInfoFromFiles": ["LicenseRef-A"]
                  } ]
                }
                """);
            var bom = source.ToCycloneDX();
            if (xml)
            {
                bom = CycloneDX.Xml.Serializer.Deserialize(CycloneDX.Xml.Serializer.Serialize(bom));
            }
            else
            {
                bom.Components[0].Licenses[0].ExpressionDetails[0].Url = "https://example.org/extra";
                bom = CycloneDX.Json.Serializer.Deserialize(CycloneDX.Json.Serializer.Serialize(bom));
            }
            var result = bom.ToSpdx();
            var info = Assert.Single(result.HasExtractedLicensingInfos);
            Assert.Equal("LicenseRef-A", Assert.Single(result.Packages[0].LicenseInfoFromFiles));
            Assert.Equal("Custom\r\nName", info.Name);
            if (!xml) { Assert.Equal("https://example.org/extra", Assert.Single(info.SeeAlsos)); }
        }

        [Theory]
        [InlineData("text/plain; charset=unknown-encoding")]
        [InlineData("text/plain (notice); charset=unknown-encoding")]
        [InlineData("text/plain; charset*=unknown-encoding")]
        [InlineData("text/plain; charset=utf-8; charset=unknown-encoding")]
        public void UnknownCharsetReportsTheLicenseAndEncoding(string contentType)
        {
            var bom = CycloneDX.Json.Serializer.Deserialize("""
                {
                  "bomFormat": "CycloneDX", "specVersion": "1.7",
                  "components": [ { "type": "library", "name": "example", "licenses": [{
                    "expression": "LicenseRef-Example",
                    "expressionDetails": [{ "licenseIdentifier": "LicenseRef-Example",
                      "text": { "encoding": "base64", "content": "YQ==" } }]
                  }] } ]
                }
                """);
            bom.Components[0].Licenses[0].ExpressionDetails[0].Text.ContentType = contentType;
            var error = Assert.Throws<InvalidOperationException>(() => bom.ToSpdx());
            Assert.Contains("LicenseRef-Example", error.Message);
            Assert.Contains("unknown-encoding", error.Message);
        }

        [Fact]
        public void ConflictingTextsForOneLicenseRefCannotBeCombined()
        {
            var bom = CycloneDX.Json.Serializer.Deserialize("""
                {
                  "bomFormat": "CycloneDX", "specVersion": "1.7",
                  "components": [ { "type": "library", "name": "example", "licenses": [{
                    "expression": "LicenseRef-Example",
                    "expressionDetails": [
                      { "licenseIdentifier": "LicenseRef-Example", "text": { "content": "Original" } },
                      { "licenseIdentifier": "LicenseRef-Example", "text": { "content": "Different" } }
                    ]
                  }] } ]
                }
                """);
            var error = Assert.Throws<InvalidOperationException>(() => bom.ToSpdx());
            Assert.Contains("LicenseRef-Example", error.Message);
        }

        [Fact]
        public void RoundTripPreservesExtractedLicensesAndEvidenceReferences()
        {
            // The two LicenseRef entries in the sample's evidence appear in reverse order.
            var path = Path.Join("Resources", "Spdx", "v2.3", "document.json");
            var source = JsonSerializer.Deserialize(File.ReadAllText(path));
            var wire = CycloneDX.Json.Serializer.Serialize(source.ToCycloneDX());
            var result = CycloneDX.Json.Serializer.Deserialize(wire).ToSpdx();

            Assert.Equal(source.Packages[0].LicenseInfoFromFiles, result.Packages[0].LicenseInfoFromFiles);
            Assert.Equal(source.Packages[0].LicenseDeclared, result.Packages[0].LicenseDeclared);
            Assert.Equal(source.HasExtractedLicensingInfos, result.HasExtractedLicensingInfos,
                (a, b) => a.LicenseId == b.LicenseId && a.ExtractedText == b.ExtractedText);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void NewOrEditedEvidenceDoesNotReuseAnExtractedLicenseId(bool editExisting)
        {
            // With one definition, the old count-based generator would pick the reserved LicenseRef-2.
            var source = JsonSerializer.Deserialize("""
                {
                  "spdxVersion": "SPDX-2.3",
                  "hasExtractedLicensingInfos": [
                    { "licenseId": "LicenseRef-2", "extractedText": "Original notice" }
                  ],
                  "packages": [ {
                    "name": "example",
                    "licenseDeclared": "LicenseRef-2 AND MIT",
                    "licenseInfoFromFiles": [ "LicenseRef-2" ]
                  } ]
                }
                """);
            var bom = source.ToCycloneDX();
            var evidence = bom.Components[0].Evidence.Licenses;
            if (!editExisting)
            {
                evidence[0] = new LicenseChoice { License = new License { Name = "Separate license" } };
            }
            evidence[0].License.Text = new AttachedText { Content = "Separate notice" };
            var wire = CycloneDX.Json.Serializer.Serialize(bom);
            var result = CycloneDX.Json.Serializer.Deserialize(wire).ToSpdx();

            Assert.Equal("LicenseRef-2 AND MIT", result.Packages[0].LicenseDeclared);
            Assert.Equal(2, result.HasExtractedLicensingInfos.Count);
            var addedId = Assert.Single(result.Packages[0].LicenseInfoFromFiles);
            Assert.NotEqual("LicenseRef-2", addedId);
            Assert.Contains(result.HasExtractedLicensingInfos, info => info.LicenseId == "LicenseRef-2" && info.ExtractedText == "Original notice");
            Assert.Contains(result.HasExtractedLicensingInfos, info => info.LicenseId == addedId && info.ExtractedText == "Separate notice");
        }

        [Theory]
        [InlineData("v2.2")]
        [InlineData("v2.3")]
        public void FromSpdxToCDXToSpdxRoundTripTest(string version)
        {
            var resourceFilename = Path.Join("Resources", "Spdx", version, "document" + ".json");
            var fileContents = File.ReadAllText(resourceFilename);

            var spdxDocument = JsonSerializer.Deserialize(fileContents);
            var cdxBom = spdxDocument.ToCycloneDX();
            var result = cdxBom.ToSpdx();
            var resultString = JsonSerializer.Serialize(result);

            Snapshot.Match(resultString, SnapshotNameExtension.Create($"{version}document"));
        }

        [Theory]
        [InlineData("v2.2")]
        [InlineData("v2.3")]
        public void FromSpdxToCDXTest(string version)
        {
            var resourceFilename = Path.Join("Resources", "Spdx",version, "document" + ".json");
            var fileContents = File.ReadAllText(resourceFilename);

            var spdxDocument = JsonSerializer.Deserialize(fileContents);
            var cdxBom = spdxDocument.ToCycloneDX();
            var resultString = CycloneDX.Json.Serializer.Serialize(cdxBom);

            Snapshot.Match(resultString, SnapshotNameExtension.Create($"{version}document"));
        }

        [Theory]
        [InlineData("assembly")]
        [InlineData("bom")]
        [InlineData("component-hashes")]
        [InlineData("component-ref")]
        [InlineData("component-swid")]
        [InlineData("component-swid-full")]
        [InlineData("component-types")]
        [InlineData("compositions")]
        [InlineData("dependency")]
        [InlineData("empty-components")]
        [InlineData("evidence")]
        [InlineData("external-reference")]
        [InlineData("license-expression")]
        [InlineData("license-id")]
        [InlineData("license-name")]
        [InlineData("metadata-author")]
        [InlineData("metadata-license")]
        [InlineData("metadata-manufacture")]
        [InlineData("metadata-supplier")]
        [InlineData("metadata-timestamp")]
        [InlineData("metadata-tool")]
        [InlineData("minimal-viable")]
        [InlineData("patch")]
        [InlineData("properties")]
        [InlineData("service")]
        [InlineData("service-empty-objects")]
        public void FromCDXToSpdxTest(string baseFilename)
        {
            var resourceFilename = Path.Join("Resources", "CycloneDX", "v1.3", $"valid-{baseFilename}-1.3.json");
            var fileContents = File.ReadAllText(resourceFilename);

            var cdxBom = CycloneDX.Json.Serializer.Deserialize(fileContents);
            // set the BOM timestamp if it hasn't been already
            // it's required for converting to SPDX
            // and if we don't set it the tests will fail because the time has changed from last test run
            cdxBom.Metadata = cdxBom.Metadata ?? new Metadata();
            cdxBom.Metadata.Timestamp = cdxBom.Metadata.Timestamp ?? new DateTime(2021, 12, 24, 12, 00, 00, DateTimeKind.Utc);

            var spdxDocument = cdxBom.ToSpdx();
            var resultString = JsonSerializer.Serialize(spdxDocument);

            Snapshot.Match(resultString, SnapshotNameExtension.Create(baseFilename));
        }

        [Theory]
        [InlineData("assembly")]
        [InlineData("bom")]
        [InlineData("component-hashes")]
        [InlineData("component-ref")]
        [InlineData("component-swid")]
        [InlineData("component-swid-full")]
        [InlineData("component-types")]
        [InlineData("compositions")]
        [InlineData("dependency")]
        [InlineData("empty-components")]
        [InlineData("evidence")]
        [InlineData("external-reference")]
        [InlineData("license-expression")]
        [InlineData("license-id")]
        [InlineData("license-name")]
        [InlineData("metadata-author")]
        [InlineData("metadata-license")]
        [InlineData("metadata-manufacture")]
        [InlineData("metadata-supplier")]
        [InlineData("metadata-timestamp")]
        [InlineData("metadata-tool")]
        [InlineData("minimal-viable")]
        [InlineData("patch")]
        [InlineData("properties")]
        [InlineData("service")]
        [InlineData("service-empty-objects")]
        public void FromCDXToSpdxToCDXRoundTripTest(string baseFilename)
        {
            var resourceFilename = Path.Join("Resources", "CycloneDX", "v1.3", $"valid-{baseFilename}-1.3.json");
            var fileContents = File.ReadAllText(resourceFilename);

            var cdxBom = CycloneDX.Json.Serializer.Deserialize(fileContents);
            // set the BOM timestamp if it hasn't been already
            // it's required for converting to SPDX
            // and if we don't set it the tests will fail because the time has changed from last test run
            cdxBom.Metadata = cdxBom.Metadata ?? new Metadata();
            cdxBom.Metadata.Timestamp = cdxBom.Metadata.Timestamp ?? new DateTime(2021, 12, 24, 12, 00, 00, DateTimeKind.Utc);

            var spdxDocument = cdxBom.ToSpdx();
            var resultBom = spdxDocument.ToCycloneDX();
            var resultString = CycloneDX.Json.Serializer.Serialize(resultBom);

            Snapshot.Match(resultString, SnapshotNameExtension.Create(baseFilename));
        }
    }
}
