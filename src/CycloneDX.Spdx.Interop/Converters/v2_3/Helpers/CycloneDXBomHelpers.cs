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
using System.Text.RegularExpressions;
using CycloneDX.Models;
using CycloneDX.Spdx.Models.v2_3;

namespace CycloneDX.Spdx.Interop.Helpers
{
    public static class CycloneDXBomHelpers
    {
        public static void AddSpdxPackages(this Bom bom, SpdxDocument doc)
        {
            if (doc.Packages == null || doc.Packages.Count == 0) { return; }
            if (bom.Components == null) { bom.Components = new List<Component>(); }
            foreach (var package in doc.Packages)
            {
                var component = new Component
                {
                    Name = package.Name,
                    Version = package.VersionInfo,
                    Copyright = package.CopyrightText,
                    Description = package.Description,
                    Properties = new List<Property>(),
                };
                component.Properties.AddSpdxElement(PropertyTaxonomy.SPDXID, package.SPDXID);
                component.Properties.AddSpdxElements(PropertyTaxonomy.ANNOTATION, package.Annotations);
                component.Properties.AddSpdxElement(PropertyTaxonomy.FILES_ANALYZED, package.FilesAnalyzed);
                component.Properties.AddSpdxElement(PropertyTaxonomy.LICENSE_COMMENTS, package.LicenseComments);
                component.Properties.AddSpdxElement(PropertyTaxonomy.LICENSE_CONCLUDED, package.LicenseConcluded);
                component.Properties.AddSpdxElement(PropertyTaxonomy.PACKAGE_FILENAME, package.PackageFileName);
                component.Properties.AddSpdxElement(PropertyTaxonomy.PACKAGE_VERIFICATION_CODE_VALUE, package.PackageVerificationCode?.PackageVerificationCodeValue);
                component.Properties.AddSpdxElements(PropertyTaxonomy.PACKAGE_VERIFICATION_CODE_EXCLUDED_FILE, package.PackageVerificationCode?.PackageVerificationCodeExcludedFiles);
                component.Properties.AddSpdxElement(PropertyTaxonomy.PACKAGE_SOURCE_INFO, package.SourceInfo);
                component.Properties.AddSpdxElement(PropertyTaxonomy.PACKAGE_SUMMARY, package.Summary);
                component.Properties.AddSpdxElement(PropertyTaxonomy.COMMENT, package.Comment);
                component.Properties.AddSpdxElement(PropertyTaxonomy.PACKAGE_BUILT_DATE, package.BuiltDate?.ToString("yyyy-MM-ddTHH:mm:ss'Z'"));
                component.Properties.AddSpdxElement(PropertyTaxonomy.PACKAGE_RELEASE_DATE, package.ReleaseDate?.ToString("yyyy-MM-ddTHH:mm:ss'Z'"));
                component.Properties.AddSpdxElement(PropertyTaxonomy.PACKAGE_VALID_UNTIL_DATE, package.ValidUntilDate?.ToString("yyyy-MM-ddTHH:mm:ss'Z'"));

                //Type
                if (package.PrimaryPackagePurpose != null)
                {
                    switch (package.PrimaryPackagePurpose)
                    {
                        case PrimaryPackagePurposeType.APPLICATION:
                            component.Type = Component.Classification.Application;
                            break;
                        case PrimaryPackagePurposeType.FIRMWARE:
                            component.Type = Component.Classification.Firmware;
                            break;
                        case PrimaryPackagePurposeType.FRAMEWORK:
                            component.Type = Component.Classification.Framework;
                            break;
                        case PrimaryPackagePurposeType.OPERATING_SYSTEM:
                            component.Type = Component.Classification.Operating_System;
                            break;
                        case PrimaryPackagePurposeType.CONTAINER:
                            component.Type = Component.Classification.Container;
                            break;
                        default:
                            component.Type = Component.Classification.Library;
                            break;
                    }
                }
                else
                {
                    component.Type = Component.Classification.Library;
                }


                if (package.LicenseInfoFromFiles != null && package.LicenseInfoFromFiles.Count > 0)
                {
                    if (component.Evidence == null) { component.Evidence = new Evidence(); }
                    if (component.Evidence.Licenses == null) { component.Evidence.Licenses = new List<LicenseChoice>(); }
                    foreach (var licenseInfo in package.LicenseInfoFromFiles)
                    {
                        if (licenseInfo.StartsWith("LicenseRef-")
                            && doc.HasExtractedLicensingInfos != null
                            && doc.HasExtractedLicensingInfos.Exists(l => l.LicenseId == licenseInfo))
                        {
                            var license = doc.HasExtractedLicensingInfos.First(l => l.LicenseId == licenseInfo);
                            component.Evidence.Licenses.Add(new LicenseChoice
                            {
                                License = new License
                                {
                                    Name = license.Name ?? licenseInfo,
                                    Text = new AttachedText
                                    {
                                        ContentType = "text/plain",
                                        Encoding = "base64",
                                        Content = license.ExtractedText.Base64Encode(),
                                    },
                                    Url = license.SeeAlsos?.FirstOrDefault(),
                                }
                            });
                        }
                        else if (licenseInfo.StartsWith("LicenseRef-") || licenseInfo.StartsWith("DocumentRef-"))
                        {
                            component.Evidence.Licenses.Add(new LicenseChoice
                            {
                                License = new License
                                {
                                    Name = licenseInfo,
                                }
                            });
                        }
                        else if (licenseInfo == "NONE" || licenseInfo == "NOASSERTION")
                        {
                            // don't do anything for this case
                        }
                        else
                        {
                            component.Evidence.Licenses.Add(new LicenseChoice
                            {
                                License = new License
                                {
                                    Id = licenseInfo,
                                }
                            });
                        }
                    }
                }

                var concluded = package.LicenseConcluded;
                if ((package.LicenseDeclared == null || package.LicenseDeclared == "NOASSERTION")
                    && !String.IsNullOrWhiteSpace(concluded) && concluded != "NONE" && concluded != "NOASSERTION")
                {
                    // CycloneDX versions 1.3 to 1.5 drop acknowledgement. Record the projected
                    // expression so an edited value is not mistaken for the original.
                    component.Properties.AddSpdxElement(PropertyTaxonomy.LICENSE_DECLARED, package.LicenseDeclared);
                    component.Properties.AddSpdxElement(PropertyTaxonomy.CONCLUDED_EXPRESSION, concluded);
                    component.Licenses = new List<LicenseChoice>
                    {
                        new LicenseChoice { Expression = concluded, Acknowledgement = LicenseAcknowledgementEnumeration.Concluded }
                    };
                }
                else if (package.LicenseDeclared == "NOASSERTION")
                {
                    component.Properties.AddSpdxElement(PropertyTaxonomy.LICENSE_DECLARED, package.LicenseDeclared);
                }
                else if (package.LicenseDeclared == "NONE")
                {
                    component.Licenses = new List<LicenseChoice>();
                }
                else if (package.LicenseDeclared != null)
                {
                    component.Licenses = new List<LicenseChoice> { new LicenseChoice { Expression = package.LicenseDeclared } };
                }

                if (package.Originator != null)
                {
                    if (package.Originator == "NOASSERTION")
                    {
                        component.Properties.AddSpdxElement(PropertyTaxonomy.PACKAGE_ORIGINATOR, package.Originator);
                    }
                    else
                    {
                        var originatorRegex = new Regex(@"(Person|Organization): (?<name>.*) \((?<email>.*)\)");
                        var originatorMatch = originatorRegex.Match(package.Originator);
                        if (originatorMatch.Success)
                        {
                            #pragma warning disable 618
                            component.Author = originatorMatch.Groups["name"].ToString();
                            #pragma warning restore 618
                            if (package.Originator.ToLowerInvariant().StartsWith("organization:"))
                            {
                                #pragma warning disable 618
                                component.Properties.AddSpdxElement(PropertyTaxonomy.PACKAGE_ORIGINATOR_ORGANIZATION, component.Author);
                                #pragma warning restore 618
                            }
                            component.Properties.AddSpdxElement(PropertyTaxonomy.PACKAGE_ORIGINATOR_EMAIL, originatorMatch.Groups["email"].ToString());
                        }
                    }
                }

                if (package.Supplier != null)
                {
                    if (package.Supplier == "NOASSERTION")
                    {
                        component.Properties.AddSpdxElement(PropertyTaxonomy.PACKAGE_SUPPLIER, package.Supplier);
                    }
                    else
                    {
                        var supplierRegex = new Regex(@"(Person|Organization): (?<name>.*) \((?<email>.*)\)");
                        var supplierMatch = supplierRegex.Match(package.Supplier);
                        if (supplierMatch.Success)
                        {
                            component.Supplier = new OrganizationalEntity
                            {
                                Name = supplierMatch.Groups["name"].ToString(),
                                Contact = new List<OrganizationalContact>
                                {
                                    new OrganizationalContact
                                    {
                                        Email = supplierMatch.Groups["email"].ToString()
                                    }
                                },
                            };
                            if (package.Supplier.ToLowerInvariant().StartsWith("organization:"))
                            {
                                component.Properties.AddSpdxElement(PropertyTaxonomy.PACKAGE_SUPPLIER_ORGANIZATION, component.Supplier.Name);
                            }
                        }
                    }
                }

                component.AddSpdxAttributionTexts(package.AttributionTexts);
                component.AddSpdxChecksums(package.Checksums);
                component.AddSpdxExternalRefs(package.ExternalRefs);
                
                if (package.DownloadLocation != null)
                {
                    if (component.ExternalReferences == null) { component.ExternalReferences = new List<ExternalReference>(); }
                    component.ExternalReferences.Add(new ExternalReference
                    {
                        Type = ExternalReference.ExternalReferenceType.Distribution,
                        Url = package.DownloadLocation,
                    });
                    component.Properties.AddSpdxElement(PropertyTaxonomy.DOWNLOAD_LOCATION, package.DownloadLocation);
                }

                if (package.Homepage != null && package.Homepage != "NOASSERTION")
                {
                    if (component.ExternalReferences == null) { component.ExternalReferences = new List<ExternalReference>(); }
                    component.ExternalReferences.Add(new ExternalReference
                    {
                        Type = ExternalReference.ExternalReferenceType.Website,
                        Url = package.Homepage,
                    });
                    component.Properties.AddSpdxElement(PropertyTaxonomy.HOMEPAGE, package.Homepage);
                }

                //TODO HasFile

                bom.Components.Add(component);
            }
        }

    }
}