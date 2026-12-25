// Follows a plot's view source and writes what it shows into the readout:
// the x range on show, whether it is a gesture's preview, how many calls
// arrived, how many plot areas the view names and, where the readout has a
// field for it, the crosshair's cursor. The last view is kept on the readout
// element as `view`.
const following = new WeakMap();

export function follow(readout, source) {
    stop(readout);

    const group = readout.closest('[data-readout]');
    const calls = group.querySelector('[data-field=calls]');
    const areas = group.querySelector('[data-field=areas]');
    const cursor = group.querySelector('[data-field=cursor]');
    let count = 0;

    const subscription = source.subscribe(view => {
        count++;
        readout.view = view;
        readout.textContent = view
            ? `${Math.round(view.x.min)}..${Math.round(view.x.max)}${view.preview ? ' preview' : ''}`
            : 'none';
        calls.textContent = String(count);
        areas.textContent = String(view?.areas.length ?? 0);
        if (cursor) {
            cursor.textContent = view?.cursor == null ? 'none' : String(Math.round(view.cursor));
        }
    });

    following.set(readout, subscription);
}

export function stop(readout) {
    following.get(readout)?.dispose();
    following.delete(readout);
}
