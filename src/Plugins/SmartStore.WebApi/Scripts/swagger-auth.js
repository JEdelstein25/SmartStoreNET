// Signs the requests of the Swagger UI ("Try it out") with Smartstore's HMAC authentication, as the Web API clients do.
// The keys come from the Authorize dialog (security schemes "PublicKey" and "SecretKey"). The UI calls sign() as its request interceptor.
(function (window) {

	function getKey(name) {
		try {
			var authorized = window.ui.authSelectors.authorized();
			var value = authorized && authorized.getIn([name, 'value']);
			return value ? String(value).trim() : '';
		}
		catch (e) {
			return '';
		}
	}

	function getHeader(headers, name) {
		for (var key in headers) {
			if (key.toLowerCase() === name.toLowerCase()) {
				return headers[key];
			}
		}
		return null;
	}

	window.smNetSwaggerAuth = {
		sign: function (request) {
			var publicKey = getKey('PublicKey'),
				secretKey = getKey('SecretKey');

			if (!publicKey || !secretKey) {
				return request;
			}

			if (!window.CryptoJS || typeof (window.CryptoJS.HmacSHA256) !== 'function' || !window.smNetConsumer) {
				console.log('CryptoJS.HmacSHA256 or smNetConsumer unavailable!');
				return request;
			}

			// Also signs the request that loads swagger.json; the server ignores the headers there.
			request.headers = request.headers || {};

			var accept = getHeader(request.headers, 'Accept');
			if (!accept) {
				accept = 'application/json';
				request.headers['Accept'] = accept;
			}

			smNetConsumer.init({ publicKey: publicKey, secretKey: secretKey });

			var data = request.body;
			if (data && typeof (data) === 'object' && !(data instanceof FormData) && !(data instanceof Blob)) {
				data = JSON.stringify(data);
			}

			var contentMd5Hash = typeof (data) === 'string' ? smNetConsumer.createContentMd5Hash(data) : '',
				timestamp = new Date().toISOString();

			// The server signs the decoded URL (WebUtility.UrlDecode, which also turns '+' into a space).
			var url = new URL(request.url, window.location.href).href;
			var decodedUrl = decodeURIComponent(url.replace(/\+/g, ' '));

			var messageRepresentation = smNetConsumer.createMessageRepresentation(contentMd5Hash, timestamp, {
				type: request.method || 'GET',
				accepts: accept,
				url: decodedUrl
			});

			request.headers['SmartStore-Net-Api-PublicKey'] = publicKey;
			request.headers['SmartStore-Net-Api-Date'] = timestamp;
			request.headers['Authorization'] = smNetConsumer.createAuthorizationHeader(smNetConsumer.createSignature(messageRepresentation));

			return request;
		}
	};

})(window);
