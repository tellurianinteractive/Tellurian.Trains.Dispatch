// The browser side of the station page: what only the browser can do.

// Opens a stream of server-sent events. EventSource reconnects by itself after a lost connection.
export function openEvents(url, listener) {
    const source = new EventSource(url);
    source.onopen = () => listener.invokeMethodAsync('OnOpenedAsync');
    source.onmessage = () => listener.invokeMethodAsync('OnEventAsync');
    source.onerror = () => listener.invokeMethodAsync('OnLostAsync');
    return { close: () => source.close() };
}
