using Newtonsoft.Json;
using RestSharp;
using System;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;

namespace RealoAPI {

    public class RealoRestClient {

        private const string UserAgent = "RealoApiClient-CSharp/2.0.0";

        private RestClient Client { get; set; }

        private string PublicKey { get; set; }
        private string PrivateKey { get; set; }

        /// <summary>
        /// Creates a new object of the custom restclient.
        /// This client contains all neccecairy headers.
        /// </summary>
        /// <param name="url"></param>
        public RealoRestClient(string publicKey, string privateKey, string url) : this(publicKey, privateKey, url, null) {
        }

        /// <summary>
        /// Same as the public constructor, but lets tests replace the HTTP transport.
        /// </summary>
        internal RealoRestClient(string publicKey, string privateKey, string url, HttpMessageHandler handler) {
            if (string.IsNullOrWhiteSpace(publicKey) || string.IsNullOrWhiteSpace(privateKey) || string.IsNullOrWhiteSpace(url)) {
                throw new ArgumentException("The public key, private key and url cannot be null or empty!");
            }

            RestClientOptions options = new RestClientOptions(url) {
                UserAgent = UserAgent
            };

            if (handler != null) {
                options.ConfigureMessageHandler = _ => handler;
            }

            Client = new RestClient(options);

            PublicKey = publicKey;
            PrivateKey = privateKey;
        }

        /// <summary>
        /// Do a GET request.
        /// </summary>
        /// <param name="resource">The resource URL</param>
        /// <returns>A RestResponse with all information</returns>
        public RestResponse Get(string resource) {
            return Execute(Method.Get, resource, null);
        }

        /// <summary>
        /// Do a POST request.
        /// </summary>
        /// <param name="obj">The object to post</param>
        /// <param name="resource">The resource URL</param>
        /// <returns>A RestResponse with all information</returns>
        public RestResponse Post(object obj, string resource) {
            return Execute(Method.Post, resource, obj);
        }

        /// <summary>
        /// Do PUT request.
        /// </summary>
        /// <param name="obj">The object to put</param>
        /// <param name="resource">The resource URL</param>
        /// <returns>A RestResponse with all information</returns>
        public RestResponse Put(object obj, string resource) {
            return Execute(Method.Put, resource, obj);
        }

        /// <summary>
        /// Do a DELETE request.
        /// </summary>
        /// <param name="resource">The resource URL</param>
        /// <returns>A RestResponse with all information</returns>
        public RestResponse Delete(string resource) {
            return Execute(Method.Delete, resource, null);
        }

        /// <summary>
        /// Builds the request, signs the exact URL and body that are sent, and executes it.
        /// </summary>
        private RestResponse Execute(Method method, string resource, object obj) {
            RestRequest request = new RestRequest(resource, method);

            string body = "";
            if (obj != null) {
                body = JsonConvert.SerializeObject(obj);
                request.AddStringBody(body, ContentType.Json);
            }

            string url = Client.BuildUri(request).AbsoluteUri;
            string signature = CreateSignature(method.ToString().ToUpperInvariant(), url, body);

            request.AddHeader("Authorization", $"Realo key=\"{PublicKey}\", version=\"1.0\", signature=\"{signature}\"");

            return Client.ExecuteAsync(request).GetAwaiter().GetResult();
        }

        /// <summary>
        /// Creates the signature to send with the authorization
        /// token to verify it is the right request. (Required by Realo)
        /// </summary>
        /// <param name="method">The method we are doing (GET, POST, PUT & DELETE)</param>
        /// <param name="url">The URL we are requesting to</param>
        /// <param name="body">Any body we send with our request</param>
        /// <returns>A signature in string form</returns>
        private string CreateSignature(string method, string url, string body) {
            string baseString = $"{method}&{url}&{body}";

            byte[] textBytes = Encoding.UTF8.GetBytes(baseString);
            byte[] keyBytes = Encoding.UTF8.GetBytes(PrivateKey);

            using (HMACSHA256 hash = new HMACSHA256(keyBytes)) {
                return Convert.ToBase64String(hash.ComputeHash(textBytes));
            }
        }
    }
}
