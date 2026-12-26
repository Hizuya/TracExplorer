using System;
using System.IO;
using TracExplorer.Common;

namespace TracExplorer.TestSupport
{
    public static class SampleEnvironment
    {
        public static TracEnvironment Create(string host)
        {
            return Create(host, useClientCertificateStore: false);
        }

        public static TracEnvironment Create(string host, bool useClientCertificateStore)
        {
            if (string.IsNullOrWhiteSpace(host) || host == "." || host == ".." ||
                host.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException(nameof(host));

            string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TracExplorer", "Test", host);
            var credentials = new InMemoryCredentialStore();
            var configuration = new XmlTracConfigurationStore(Path.Combine(directory, "Servers.config"),
                credentials, SampleCatalog.CreateConfiguration);
            var operations = new SampleTracOperations();
            return new TracEnvironment(operations, configuration, credentials, directory,
                usesServerAuthentication: false, usesClientCertificateStore: useClientCertificateStore,
                checkNewServerConnection: operations.CheckNewServerConnection);
        }
    }
}
