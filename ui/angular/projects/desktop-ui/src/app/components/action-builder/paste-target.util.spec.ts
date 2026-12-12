import { isBackgroundClick, offersPasteMenu } from './paste-target.util';

function contextMenuOn(target: Element): MouseEvent {
  const event = new MouseEvent('contextmenu');
  Object.defineProperty(event, 'target', { value: target });
  return event;
}

describe('offersPasteMenu', () => {
  let list: HTMLElement;

  beforeEach(() => {
    list = document.createElement('div');
    list.className = 'action-list';
    list.innerHTML = `
      <div class="action-card-wrapper">
        <button class="drag-handle"></button>
        <div class="action-card">
          <div class="action-card-header"></div>
          <div class="action-card-body"><input class="param" /></div>
        </div>
      </div>`;
    document.body.appendChild(list);
  });

  afterEach(() => list.remove());

  it('offers the menu on the list itself', () => {
    expect(offersPasteMenu(contextMenuOn(list))).toBeTrue();
  });

  it('leaves a parameter field its own text menu', () => {
    expect(offersPasteMenu(contextMenuOn(list.querySelector('.param')!))).toBeFalse();
  });

  it('leaves a card to its own menu', () => {
    expect(offersPasteMenu(contextMenuOn(list.querySelector('.action-card-header')!))).toBeFalse();
    expect(offersPasteMenu(contextMenuOn(list.querySelector('.action-card-body')!))).toBeFalse();
  });
});

describe('isBackgroundClick', () => {
  let list: HTMLElement;

  beforeEach(() => {
    list = document.createElement('div');
    list.className = 'action-list';
    list.innerHTML = `
      <div class="action-card-wrapper">
        <div class="action-card"><div class="action-card-header"></div></div>
        <shared-context-menu><shared-overlay-panel><button class="menu-item"></button></shared-overlay-panel></shared-context-menu>
      </div>`;
    document.body.appendChild(list);
  });

  afterEach(() => list.remove());

  function clickOn(target: Element): MouseEvent {
    const event = new MouseEvent('click');
    Object.defineProperty(event, 'target', { value: target });
    return event;
  }

  it('counts a click on the list itself', () => {
    expect(isBackgroundClick(clickOn(list))).toBeTrue();
  });

  it('ignores a click on a card or inside a menu that renders next to it', () => {
    expect(isBackgroundClick(clickOn(list.querySelector('.action-card-header')!))).toBeFalse();
    expect(isBackgroundClick(clickOn(list.querySelector('.menu-item')!))).toBeFalse();
  });
});
