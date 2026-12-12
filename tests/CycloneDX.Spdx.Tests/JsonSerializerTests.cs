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
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Xunit;
using Snapshooter;
using Snapshooter.Xunit;
using CycloneDX.Spdx.Serialization;
using CycloneDX.Spdx.Validation;

namespace CycloneDX.Spdx.Tests
{
    public class JsonSerializerTests
    {
        [Theory]
        [InlineData("OPERATING-SYSTEM")]
        [InlineData("OPERATING_SYSTEM")]
        public void OperatingSystemPurposeRoundTripsWithCanonicalSpelling(string spelling)
        {
            var source = JsonNode.Parse(File.ReadAllText(Path.Join("Resources", "v2.3", "operating-system-package.json")));
            source["packages"][0]["primaryPackagePurpose"] = spelling;
            var input = source.ToJsonString();

            Assert.True(JsonValidator.Validate(input).Valid);
            var output = JsonSerializer.Serialize(JsonSerializer.Deserialize(input));
            var purpose = JsonNode.Parse(output)["packages"][0]["primaryPackagePurpose"];
            Assert.Equal("OPERATING-SYSTEM", purpose.GetValue<string>());
            var validation = JsonValidator.Validate(output);
            Assert.True(validation.Valid, string.Join(Environment.NewLine, validation.Messages));
        }

        [Theory]
        [InlineData("document")]
        [InlineData("document-with-hyphens-in-external-reference-category")]
        public void JsonRoundTripTest(string baseFilename)
        {
            var resourceFilename = Path.Join("Resources", "v2.3", baseFilename + ".json");
            var document = File.ReadAllText(resourceFilename);

            var spdxDocument = JsonSerializer.Deserialize(document);
            var result = JsonSerializer.Serialize(spdxDocument);

            Snapshot.Match(result, SnapshotNameExtension.Create(baseFilename));
        }

        [Theory]
        [InlineData("document")]
        [InlineData("document-with-hyphens-in-external-reference-category")]
        public async Task JsonAsyncRoundTripTest(string baseFilename)
        {
            var resourceFilename = Path.Join("Resources", "v2.3", baseFilename + ".json");

            using (var jsonStream = File.OpenRead(resourceFilename))
            using (var outputStream = new MemoryStream())
            {
                var spdxDocument = await JsonSerializer.DeserializeAsync(jsonStream);
                await JsonSerializer.SerializeAsync(spdxDocument, outputStream);
                var result = System.Text.Encoding.UTF8.GetString(outputStream.ToArray());
                 Snapshot.Match(result, SnapshotNameExtension.Create(baseFilename));
            }
        }
    }
}
