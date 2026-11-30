using Newtonsoft.Json;
using RealoAPI.Models;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace RealoAPI.Tests {

    public class SimpleTests {

        private const string PublicKey = "pub-key";
        private const string PrivateKey = "priv-key";
        private const string BaseUrl = "https://api-sandbox.realo.com/1.0/";

        private sealed class RecordedRequest {
            public HttpMethod Method;
            public string Url;
            public string Authorization;
            public string UserAgent;
            public string Body;
        }

        private sealed class FakeHandler : HttpMessageHandler {
            private readonly string _json;
            public List<RecordedRequest> Requests { get; } = new List<RecordedRequest>();

            public FakeHandler(string json) {
                _json = json;
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
                Requests.Add(new RecordedRequest {
                    Method = request.Method,
                    Url = request.RequestUri.AbsoluteUri,
                    Authorization = request.Headers.Authorization != null
                        ? request.Headers.Authorization.ToString()
                        : string.Join(",", request.Headers.GetValues("Authorization")),
                    UserAgent = request.Headers.UserAgent.ToString(),
                    Body = request.Content != null ? await request.Content.ReadAsStringAsync() : null
                });

                return new HttpResponseMessage(HttpStatusCode.OK) {
                    Content = new StringContent(_json, Encoding.UTF8, "application/json")
                };
            }
        }

        private static (Listings, FakeHandler) Create(string json) {
            FakeHandler handler = new FakeHandler(json);
            RealoRestClient client = new RealoRestClient(PublicKey, PrivateKey, BaseUrl, handler);
            return (new Listings(client), handler);
        }

        // Independent implementation of the documented scheme (same as the PHP client).
        private static string Expected(string method, string url, string body) {
            using (HMACSHA256 hmac = new HMACSHA256(Encoding.UTF8.GetBytes(PrivateKey))) {
                string sig = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(method + "&" + url + "&" + body)));
                return $"Realo key=\"{PublicKey}\", version=\"1.0\", signature=\"{sig}\"";
            }
        }

        [Fact]
        public void GetAll() {
            (Listings listings, FakeHandler handler) = Create("[{\"Type\":\"APARTMENT\",\"Way\":\"SALE\",\"Price\":250000}]");

            Listing[] result = listings.GetAll(1);

            Assert.Single(result);
            Assert.Equal(ListingType.APARTMENT, result[0].Type);
            Assert.Equal(250000, result[0].Price);

            RecordedRequest req = Assert.Single(handler.Requests);
            string url = "https://api-sandbox.realo.com/1.0/agencies/1/listings";
            Assert.Equal(HttpMethod.Get, req.Method);
            Assert.Equal(url, req.Url);
            Assert.Equal(Expected("GET", url, ""), req.Authorization);
            Assert.Equal("RealoApiClient-CSharp/2.0.0", req.UserAgent);
        }

        [Fact]
        public void Add() {
            (Listings listings, FakeHandler handler) = Create("{\"Data\":{\"Id\":42}}");
            Listing listing = new Listing(ListingType.APARTMENT, ListingWay.SALE) { Price = 100 };

            int id = listings.Add(listing, 1);

            Assert.Equal(42, id);
            RecordedRequest req = Assert.Single(handler.Requests);
            string url = "https://api-sandbox.realo.com/1.0/agencies/1/listings";
            Assert.Equal(HttpMethod.Post, req.Method);
            Assert.Equal(url, req.Url);
            // Body is the Newtonsoft serialization (attributes/converters honoured), sent and signed verbatim.
            Assert.Equal(JsonConvert.SerializeObject(listing), req.Body);
            Assert.Contains("\"Type\":\"APARTMENT\"", req.Body);
            Assert.Contains("\"Way\":\"SALE\"", req.Body);
            Assert.Equal(Expected("POST", url, req.Body), req.Authorization);
        }

        [Fact]
        public void Update() {
            (Listings listings, FakeHandler handler) = Create("{\"Success\":true}");
            Listing listing = new Listing(ListingType.HOUSE, ListingWay.RENT);

            Assert.True(listings.Update(listing, 7));

            RecordedRequest req = Assert.Single(handler.Requests);
            string url = "https://api-sandbox.realo.com/1.0/listings/7";
            Assert.Equal(HttpMethod.Put, req.Method);
            Assert.Equal(url, req.Url);
            Assert.Equal(JsonConvert.SerializeObject(listing), req.Body);
            Assert.Equal(Expected("PUT", url, req.Body), req.Authorization);
        }

        [Fact]
        public void Delete() {
            (Listings listings, FakeHandler handler) = Create("{\"Success\":true}");

            Assert.True(listings.Delete(7));

            RecordedRequest req = Assert.Single(handler.Requests);
            string url = "https://api-sandbox.realo.com/1.0/listings/7";
            Assert.Equal(HttpMethod.Delete, req.Method);
            Assert.Equal(url, req.Url);
            Assert.Null(req.Body);
            Assert.Equal(Expected("DELETE", url, ""), req.Authorization);
        }

        [Fact]
        public void Publish() {
            (Listings listings, FakeHandler handler) = Create("{\"Success\":true}");

            Assert.True(listings.Publish(7));

            RecordedRequest req = Assert.Single(handler.Requests);
            string url = "https://api-sandbox.realo.com/1.0/listings/7/publish";
            Assert.Equal(HttpMethod.Get, req.Method);
            Assert.Equal(url, req.Url);
            Assert.Equal(Expected("GET", url, ""), req.Authorization);
        }
    }

}
