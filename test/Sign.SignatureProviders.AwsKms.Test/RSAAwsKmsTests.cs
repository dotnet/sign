// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE.txt file in the project root for more information.

using System.Security.Cryptography;
using Amazon.KeyManagementService;
using Amazon.KeyManagementService.Model;
using NSubstitute;

namespace Sign.SignatureProviders.AwsKms.Test
{
    public class RSAAwsKmsTests
    {
        private readonly IAmazonKeyManagementService _kmsClient = Substitute.For<IAmazonKeyManagementService>();
        private readonly RSA _rsaPublicKey = Substitute.For<RSA>();
        private const string TestKeyId = "test-key-id";

        [Fact]
        public void Constructor_WhenKmsClientIsNull_Throws()
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
                () => new RSAAwsKms(kmsClient: null!, TestKeyId, _rsaPublicKey));

            Assert.Equal("kmsClient", exception.ParamName);
        }

        [Fact]
        public void Constructor_WhenKeyIdIsNull_Throws()
        {
            ArgumentException exception = Assert.Throws<ArgumentNullException>(
                () => new RSAAwsKms(_kmsClient, keyId: null!, _rsaPublicKey));

            Assert.Equal("keyId", exception.ParamName);
        }

        [Fact]
        public void Constructor_WhenKeyIdIsEmpty_Throws()
        {
            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => new RSAAwsKms(_kmsClient, keyId: "", _rsaPublicKey));

            Assert.Equal("keyId", exception.ParamName);
        }

        [Fact]
        public void Constructor_WhenRsaPublicKeyIsNull_Throws()
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
                () => new RSAAwsKms(_kmsClient, TestKeyId, rsaPublicKey: null!));

            Assert.Equal("rsaPublicKey", exception.ParamName);
        }

        [Fact]
        public void Dispose_DisposesRSAPublicKey()
        {
            RecordingRSA rsaPublicKey = new();
            RSAAwsKms rsaAwsKms = new(_kmsClient, TestKeyId, rsaPublicKey);
            rsaAwsKms.Dispose();

            Assert.Equal(1, rsaPublicKey.DisposeTrueCallCount);
        }

        [Fact]
        public void ExportParameters_IncludePrivateParametersIsTrue_Throws()
        {
            using RSAAwsKms rsaAwsKms = new(_kmsClient, TestKeyId, _rsaPublicKey);

            Assert.Throws<NotSupportedException>(
                () => rsaAwsKms.ExportParameters(true));
        }

        [Fact]
        public void ExportParameters_IncludePrivateParametersIsFalse_UsesExportParametersOfPublicKey()
        {
            using RSAAwsKms rsaAwsKms = new(_kmsClient, TestKeyId, _rsaPublicKey);

            rsaAwsKms.ExportParameters(false);

            _rsaPublicKey.Received(1).ExportParameters(false);
        }

        [Fact]
        public void ImportParameters_Throws()
        {
            using RSAAwsKms rsaAwsKms = new(_kmsClient, TestKeyId, _rsaPublicKey);

            Assert.Throws<NotImplementedException>(
                () => rsaAwsKms.ImportParameters(default));
        }

        [Fact]
        public void SignHash_WhenPaddingIsNotPkcs1_Throws()
        {
            using RSAAwsKms rsaAwsKms = new(_kmsClient, TestKeyId, _rsaPublicKey);

            byte[] hash = new byte[32];
            HashAlgorithmName hashAlgorithmName = HashAlgorithmName.SHA256;
            RSASignaturePadding padding = RSASignaturePadding.Pss;

            Assert.Throws<NotSupportedException>(
                () => rsaAwsKms.SignHash(hash, hashAlgorithmName, padding));
        }

        [Fact]
        public void SignHash_WhenHashAlgorithmIsNotSupported_Throws()
        {
            using RSAAwsKms rsaAwsKms = new(_kmsClient, TestKeyId, _rsaPublicKey);

            byte[] hash = new byte[16];
            HashAlgorithmName hashAlgorithmName = HashAlgorithmName.MD5;
            RSASignaturePadding padding = RSASignaturePadding.Pkcs1;

            Assert.Throws<NotSupportedException>(
                () => rsaAwsKms.SignHash(hash, hashAlgorithmName, padding));
        }

        [Fact]
        public void SignHash_CallsKmsSignAsync()
        {
            byte[] expectedSignature = new byte[] { 1, 2, 3, 4 };
            SignResponse signResponse = new()
            {
                Signature = new MemoryStream(expectedSignature)
            };

            _kmsClient
                .SignAsync(Arg.Any<SignRequest>(), Arg.Any<CancellationToken>())
                .Returns(signResponse);

            using RSAAwsKms rsaAwsKms = new(_kmsClient, TestKeyId, _rsaPublicKey);

            byte[] hash = new byte[32];
            HashAlgorithmName hashAlgorithmName = HashAlgorithmName.SHA256;
            RSASignaturePadding padding = RSASignaturePadding.Pkcs1;

            byte[] signature = rsaAwsKms.SignHash(hash, hashAlgorithmName, padding);

            Assert.Equal(expectedSignature, signature);
            _kmsClient.Received(1).SignAsync(
                Arg.Is<SignRequest>(r =>
                    r.KeyId == TestKeyId &&
                    r.MessageType == MessageType.DIGEST &&
                    r.SigningAlgorithm == SigningAlgorithmSpec.RSASSA_PKCS1_V1_5_SHA_256),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public void VerifyHash_UsesPublicKey()
        {
            using RSAAwsKms rsaAwsKms = new(_kmsClient, TestKeyId, _rsaPublicKey);

            byte[] hash = [];
            byte[] signature = [];
            HashAlgorithmName hashAlgorithmName = HashAlgorithmName.SHA256;
            RSASignaturePadding padding = RSASignaturePadding.Pkcs1;

            rsaAwsKms.VerifyHash(hash, signature, hashAlgorithmName, padding);

            _rsaPublicKey.Received(1).VerifyHash(hash, signature, hashAlgorithmName, padding);
        }
        private sealed class RecordingRSA : RSA
        {
            internal int DisposeTrueCallCount { get; private set; }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    DisposeTrueCallCount++;
                }

                base.Dispose(disposing);
            }

            public override RSAParameters ExportParameters(bool includePrivateParameters) => default;

            public override void ImportParameters(RSAParameters parameters)
            {
            }
        }
    }
}
