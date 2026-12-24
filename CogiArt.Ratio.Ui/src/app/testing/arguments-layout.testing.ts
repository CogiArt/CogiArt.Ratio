// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Spec helper: jsdom lays nothing out, so the arguments box of a confirmation card would never be measured and Allow would rest.
 * This gives that box, and no other element, a height and a content height.
 * @param layout - The box height and the content height to report, read on every measure
 */
const BOX_CLASS = 'ratio-confirm-arguments';
const FITTING = { height: 100, content: 100 };

export function fakeArgumentsLayout(layout: () => { height: number; content: number } = () => FITTING): () => void {
  const heights = vi.spyOn(HTMLElement.prototype, 'clientHeight', 'get').mockImplementation(function (this: HTMLElement) {
    return this.classList.contains(BOX_CLASS) ? layout().height : 0;
  });
  const contents = vi.spyOn(HTMLElement.prototype, 'scrollHeight', 'get').mockImplementation(function (this: HTMLElement) {
    return this.classList.contains(BOX_CLASS) ? layout().content : 0;
  });
  return () => {
    heights.mockRestore();
    contents.mockRestore();
  };
}
