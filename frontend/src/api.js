const baseUrl = (import.meta.env?.VITE_API_BASE_URL || 'http://localhost:8080').replace(/\/$/, '');

export async function request(path, { method = 'GET', body, headers, signal } = {}) {
  const options = { method, signal, headers };

  if (body !== undefined) {
    options.headers = { 'Content-Type': 'application/json', ...headers };
    options.body = JSON.stringify(body);
  }

  let response;
  try {
    response = await fetch(baseUrl + path, options);
  } catch (error) {
    if (error.name === 'AbortError') {
      throw error;
    }

    throw new Error('Cannot reach the server. Check your connection and try again.');
  }

  const result = await response.json().catch(() => null);
  if (!response.ok) {
    const fallback = `Request failed (HTTP ${response.status}). Try again.`;
    throw new Error(result?.error || fallback);
  }

  if (result === null) {
    throw new Error('The server returned an unreadable response. Please retry.');
  }

  return result;
}
