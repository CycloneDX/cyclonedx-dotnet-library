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

        [Theory]
        [InlineData(null, SpecificationVersion.v1_7)]
        [InlineData("NOASSERTION", SpecificationVersion.v1_6)]
        [InlineData(null, SpecificationVersion.v1_5)]
        public void ConcludedLicenseIsVisibleWithoutBecomingADeclaration(string declared, SpecificationVersion version)
        {
            var source = JsonSerializer.Deserialize("""
                {
                  "spdxVersion": "SPDX-2.3",
                  "packages": [{ "name": "example", "licenseConcluded": "MIT OR Apache-2.0" }]
                }
                """);
            var package = Assert.Single(source.Packages);
            package.LicenseDeclared = declared;
            var bom = source.ToCycloneDX();
            bom.SpecVersion = version;
            var result = CycloneDX.Json.Serializer.Deserialize(CycloneDX.Json.Serializer.Serialize(bom));

            var choice = Assert.Single(Assert.Single(result.Components).Licenses);
            Assert.Equal(package.LicenseConcluded, choice.Expression);
            if (version >= SpecificationVersion.v1_6)
            {
                Assert.Equal(LicenseAcknowledgementEnumeration.Concluded, choice.Acknowledgement);
            }
            var roundTrip = Assert.Single(result.ToSpdx().Packages);
            Assert.Equal(package.LicenseConcluded, roundTrip.LicenseConcluded);
            Assert.Null(roundTrip.LicenseDeclared);
        }

        [Theory]
        [InlineData(SpecificationVersion.v1_0)]
        [InlineData(SpecificationVersion.v1_1)]
        [InlineData(SpecificationVersion.v1_2)]
        public void LegacyXmlDoesNotTurnAConclusionIntoADeclaration(SpecificationVersion version)
        {
            var source = JsonSerializer.Deserialize("""
                { "spdxVersion": "SPDX-2.3", "packages": [{ "name": "example", "licenseConcluded": "MIT" }] }
                """);
            var bom = source.ToCycloneDX();
            bom.SpecVersion = version;

            var wire = CycloneDX.Xml.Serializer.Serialize(bom);

            Assert.DoesNotContain("<expression", wire);
            Assert.Equal("MIT", Assert.Single(Assert.Single(bom.Components).Licenses).Expression);
        }

        [Fact]
        public void DowngradedExpressionTracksOnlyTheOriginalConclusion()
        {
            var source = JsonSerializer.Deserialize("""
                { "spdxVersion": "SPDX-2.3", "packages": [{ "name": "example", "licenseConcluded": "MIT" }] }
                """);
            var bom = source.ToCycloneDX();
            bom.SpecVersion = SpecificationVersion.v1_3;
            var saved = CycloneDX.Xml.Serializer.Deserialize(CycloneDX.Xml.Serializer.Serialize(bom));
            saved.SpecVersion = SpecificationVersion.v1_2;
            Assert.DoesNotContain("<expression", CycloneDX.Xml.Serializer.Serialize(saved));

            saved.SpecVersion = SpecificationVersion.v1_7;
            var choice = Assert.Single(Assert.Single(saved.Components).Licenses);
            Assert.Null(Assert.Single(saved.ToSpdx().Packages).LicenseDeclared);
            choice.Acknowledgement = LicenseAcknowledgementEnumeration.Declared;
            Assert.Equal("MIT", Assert.Single(saved.ToSpdx().Packages).LicenseDeclared);
            saved.SpecVersion = SpecificationVersion.v1_2;
            Assert.Contains(">MIT</expression>", CycloneDX.Xml.Serializer.Serialize(saved));
            choice.Acknowledgement = null;
            choice.Expression = "ISC";
            Assert.Equal("ISC", Assert.Single(saved.ToSpdx().Packages).LicenseDeclared);
            Assert.Contains(">ISC</expression>", CycloneDX.Xml.Serializer.Serialize(saved));
        }

        [Theory]
        [InlineData("MIT", LicenseAcknowledgementEnumeration.Declared, "MIT", "MIT")]
        [InlineData("ISC", LicenseAcknowledgementEnumeration.Concluded, null, "ISC")]
        public void KeepAnEditedAcknowledgementAcrossDowngrades(string expression,
            LicenseAcknowledgementEnumeration acknowledgement, string declared, string concluded)
        {
            var source = JsonSerializer.Deserialize("""
                { "spdxVersion": "SPDX-2.3", "packages": [{ "name": "example", "licenseConcluded": "MIT" }] }
                """);
            var bom = source.ToCycloneDX();
            var choice = bom.Components[0].Licenses[0];
            choice.Expression = expression;
            choice.Acknowledgement = acknowledgement;
            bom.SpecVersion = SpecificationVersion.v1_5;
            var older = CycloneDX.Json.Serializer.Deserialize(CycloneDX.Json.Serializer.Serialize(bom));

            var package = Assert.Single(older.ToSpdx().Packages);
            Assert.Equal(declared, package.LicenseDeclared);
            Assert.Equal(concluded, package.LicenseConcluded);
            older.SpecVersion = SpecificationVersion.v1_2;
            var legacy = CycloneDX.Xml.Serializer.Deserialize(CycloneDX.Xml.Serializer.Serialize(older));
            Assert.Equal(declared, Assert.Single(legacy.ToSpdx().Packages).LicenseDeclared);
        }

        [Fact]
        public void LegacyXmlDropsOnlyTheProjectedExpressionBeforeSelectingOne()
        {
            var bom = CycloneDX.Json.Serializer.Deserialize("""
                {
                  "bomFormat": "CycloneDX", "specVersion": "1.7",
                  "components": [{
                    "type": "library", "name": "example",
                    "licenses": [{ "expression": "MIT" }, { "expression": "ISC" }],
                    "properties": [
                      { "name": "spdx:license-concluded:expression", "value": "MIT" },
                      { "name": "spdx:license-concluded:expression", "value": "ISC" }
                    ]
                  }]
                }
                """);
            bom.SpecVersion = SpecificationVersion.v1_2;
            var legacy = CycloneDX.Xml.Serializer.Deserialize(CycloneDX.Xml.Serializer.Serialize(bom));
            Assert.Equal("ISC", Assert.Single(legacy.ToSpdx().Packages).LicenseDeclared);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void KeepUnrelatedConclusionsBesideAProjectedExpression(bool viaIntermediate)
        {
            var source = JsonSerializer.Deserialize("""
                { "spdxVersion": "SPDX-2.3", "packages": [{ "name": "example", "licenseConcluded": "MIT" }] }
                """);
            var bom = source.ToCycloneDX();
            bom.Components[0].Licenses.Insert(0, new LicenseChoice
            {
                Expression = "ISC", Acknowledgement = LicenseAcknowledgementEnumeration.Concluded
            });
            if (viaIntermediate)
            {
                bom.SpecVersion = SpecificationVersion.v1_5;
                bom = CycloneDX.Xml.Serializer.Deserialize(CycloneDX.Xml.Serializer.Serialize(bom));
            }

            bom.SpecVersion = SpecificationVersion.v1_2;
            var legacy = CycloneDX.Xml.Serializer.Deserialize(CycloneDX.Xml.Serializer.Serialize(bom));
            Assert.Equal("ISC", Assert.Single(Assert.Single(legacy.Components).Licenses).Expression);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("NONE")]
        [InlineData("NOASSERTION")]
        public void ConcludedSentinelsAreNotLicenseExpressions(string concluded)
        {
            var source = JsonSerializer.Deserialize("""
                { "spdxVersion": "SPDX-2.3", "packages": [{ "name": "example" }] }
                """);
            Assert.Single(source.Packages).LicenseConcluded = concluded;
            Assert.Null(Assert.Single(source.ToCycloneDX().Components).Licenses);
        }

        [Fact]
        public void ConcludedLicenseUsesTheIdOrPreservesTheSpdxProperty()
        {
            var bom = CycloneDX.Json.Serializer.Deserialize("""
                {
                  "bomFormat": "CycloneDX", "specVersion": "1.6",
                  "components": [{
                    "type": "library", "name": "example",
                    "licenses": [{ "license": { "id": "MIT", "acknowledgement": "concluded" } }]
                  }, {
                    "type": "library", "name": "named",
                    "licenses": [{ "license": { "name": "MIT License", "acknowledgement": "concluded" } }],
                    "properties": [{ "name": "spdx:license-concluded", "value": "MIT" }]
                  }]
                }
                """);
            var packages = bom.ToSpdx().Packages;
            Assert.Equal(2, packages.Count);
            Assert.All(packages, package =>
            {
                Assert.Equal("MIT", package.LicenseConcluded);
                Assert.Null(package.LicenseDeclared);
            });
        }
    }
}
