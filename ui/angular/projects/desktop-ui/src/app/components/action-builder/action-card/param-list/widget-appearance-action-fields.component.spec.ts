import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgModel } from '@angular/forms';
import { By } from '@angular/platform-browser';
import { Subject } from 'rxjs';

import { ActionBlock, ActionBlockParameter, WIDGET_APPEARANCE_RESET } from '@macro-deck/runtime';
import { ApiService, IconImageService } from '@shared';
import { ColorPickerComponent } from '../../../forms/color-picker/color-picker.component';
import { SelectComponent } from '../../../forms/select/select.component';
import { WidgetFontAppearanceControlComponent } from '../../../widget-appearance/widget-font-appearance-control.component';
import { WidgetIconDisplayControlComponent } from '../../../widget-appearance/widget-icon-display-control.component';
import { ActionOptionsService } from '../../../../services/action-options.service';
import { FontService } from '../../../../services/font.service';
import { ActionFlowStore } from '../../services/action-flow.store';
import { WidgetAppearanceActionFieldsComponent } from './widget-appearance-action-fields.component';
import { provideColorPaletteTesting } from '../../../../../testing/color-palette-test-support';

describe('WidgetAppearanceActionFieldsComponent', () => {
  let fixture: ComponentFixture<WidgetAppearanceActionFieldsComponent>;
  let options: jasmine.SpyObj<ActionOptionsService>;
  let ownerId: string | undefined;
  let updateParam: jasmine.Spy;

  const block = (actionId: string, target = 'clock'): ActionBlock => ({
    id: 'action-1', type: 'action', blockType: `app.macro-deck.widget.${actionId}`, label: actionId, color: '',
    integrationId: 'app.macro-deck.widget', actionId,
    parameters: [
      { name: 'widget', type: 'widget-target', label: 'Widget', value: target },
      { name: 'state', type: 'dynamic-choice', label: 'State', value: 'current' },
      { name: 'style', type: 'choice', label: 'Style', value: '' },
      { name: 'color', type: 'color', label: 'Color', value: '' },
    ],
  });

  beforeEach(async () => {
    ownerId = undefined;
    updateParam = jasmine.createSpy('updateParam');
    options = jasmine.createSpyObj<ActionOptionsService>('ActionOptionsService', ['getOptions', 'loadLabeledOptions']);
    options.loadLabeledOptions.and.resolveTo({ options: [] });
    options.getOptions.and.resolveTo({ options: [], allowsCustomValue: false });

    const apiSpy = jasmine.createSpyObj<ApiService>('ApiService', ['onNotification']);
    apiSpy.onNotification.and.callFake(() => new Subject());
    Object.defineProperty(apiSpy, 'connectionStateSignal', { value: signal('disconnected') });

    await TestBed.configureTestingModule({
      imports: [WidgetAppearanceActionFieldsComponent],
      providers: [
        provideZonelessChangeDetection(), ...provideColorPaletteTesting(),
        { provide: ActionOptionsService, useValue: options },
        { provide: FontService, useValue: { families: signal([]), loadSystemFonts: () => Promise.resolve(),
          faceById: () => undefined, facesForFamily: () => [] } },
        { provide: IconImageService, useValue: { getIconUrl: () => null } },
        { provide: ActionFlowStore, useValue: { updateParam, pickerVariables: () => [],
          previewScope: () => 'global', previewScopeRefId: () => ownerId,
          previewOwnerWidgetId: () => ownerId } },
        { provide: ApiService, useValue: apiSpy },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(WidgetAppearanceActionFieldsComponent);
  });

  it('uses the shared border control and keeps its explicit Unchanged style', async () => {
    options.getOptions.and.resolveTo({
      options: [{ value: 'clock', metadata: { appearanceProperties: 'Border,BorderColor' } }],
      allowsCustomValue: false,
    });
    fixture.componentRef.setInput('block', block('set-border'));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('shared-widget-border-control')).not.toBeNull();
    expect(fixture.nativeElement.textContent).toContain('Unchanged');
    expect(fixture.nativeElement.textContent).toContain('Color');
  });

  it('names the fields of the font and border controls after their visible labels', async () => {
    options.getOptions.and.resolveTo({
      options: [{ value: 'clock', metadata: { appearanceProperties: 'Border,BorderColor,Font,LabelFont' } }],
      allowsCustomValue: false,
    });
    const namesFor = async (actionId: string): Promise<string[]> => {
      fixture.componentRef.setInput('block', block(actionId));
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();
      const host = fixture.nativeElement as HTMLElement;
      const names = [...host.querySelectorAll('[aria-labelledby]')]
        .map(element => document.getElementById(element.getAttribute('aria-labelledby')!.split(' ')[0])?.textContent ?? '');
      return [...names, ...[...host.querySelectorAll('input[aria-label]')].map(input => input.getAttribute('aria-label')!)];
    };

    expect(await namesFor('set-border')).toEqual(jasmine.arrayContaining(['Style', 'Color']));
    expect(fixture.nativeElement.querySelector('.cp-label')).toBeNull();
    expect(await namesFor('set-font')).toEqual(jasmine.arrayContaining(['Font', 'Style', 'Size (%)']));
  });

  it('offers an accent color picker on a slider and history graph but not on a button', async () => {
    options.getOptions.and.resolveTo({
      options: [
        { value: 'slider', metadata: { appearanceProperties: 'Label,BackgroundColor,AccentColor' } },
        { value: 'graph', metadata: { appearanceProperties: 'Label,Border,BorderColor,AccentColor' } },
        { value: 'button', metadata: { appearanceProperties: 'Label,BackgroundColor,LabelColor' } },
      ],
      allowsCustomValue: false,
    });

    const pickerShownFor = async (target: string): Promise<boolean> => {
      fixture.componentRef.setInput('block', block('set-accent-color', target));
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();
      return fixture.nativeElement.querySelector('shared-color-picker') !== null;
    };

    expect(await pickerShownFor('slider')).toBeTrue();
    expect(await pickerShownFor('graph')).toBeTrue();
    expect(await pickerShownFor('button')).toBeFalse();
  });

  it('hides a known unsupported appearance setting instead of rendering a dead control', async () => {
    options.getOptions.and.resolveTo({
      options: [{ value: 'clock', metadata: { appearanceProperties: 'Border,BorderColor' } }],
      allowsCustomValue: false,
    });
    fixture.componentRef.setInput('block', block('set-icon'));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('shared-widget-icon-control')).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('does not support this appearance setting');
  });

  it('resolves This widget through its owner and hides an unsupported appearance setting', async () => {
    ownerId = 'clock';
    options.getOptions.and.resolveTo({
      options: [{ value: 'clock', metadata: { appearanceProperties: 'Border,BorderColor' } }],
      allowsCustomValue: false,
    });
    fixture.componentRef.setInput('block', block('set-icon', '$self'));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(options.getOptions).toHaveBeenCalled();
    expect(fixture.nativeElement.querySelector('shared-widget-icon-control')).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('does not support this appearance setting');
  });

  it('remains permissive for This widget when its owner cannot be resolved', async () => {
    fixture.componentRef.setInput('block', block('set-icon', '$self'));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(options.getOptions).not.toHaveBeenCalled();
    expect(fixture.nativeElement.querySelector('shared-widget-icon-control')).not.toBeNull();
  });

  it('remains permissive when capability lookup fails', async () => {
    options.getOptions.and.rejectWith(new Error('transport failed'));
    fixture.componentRef.setInput('block', block('set-icon'));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('shared-widget-icon-control')).not.toBeNull();
  });

  it('does not let a delayed capability response replace a newer target selection', async () => {
    let resolveFirst!: (value: { options: Array<{ value: string; metadata: Record<string, string> }>;
      allowsCustomValue: boolean }) => void;
    const first = new Promise<{ options: Array<{ value: string; metadata: Record<string, string> }>;
      allowsCustomValue: boolean }>(resolve => { resolveFirst = resolve; });
    options.getOptions.and.returnValues(
      first,
      Promise.resolve({ options: [{ value: 'weather', metadata: { appearanceProperties: 'Icon,Border,BorderColor' } }],
        allowsCustomValue: false }),
    );
    fixture.componentRef.setInput('block', block('set-icon', 'clock'));
    fixture.detectChanges();
    fixture.componentRef.setInput('block', block('set-icon', 'weather'));
    fixture.detectChanges();
    await Promise.resolve();
    await Promise.resolve();
    fixture.detectChanges();

    resolveFirst({ options: [{ value: 'clock', metadata: { appearanceProperties: 'Border,BorderColor' } }],
      allowsCustomValue: false });
    await Promise.resolve();
    await Promise.resolve();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('shared-widget-icon-control')).not.toBeNull();
  });

  it('offers a resettable colour for Set Icon Color and writes the picked colour', async () => {
    options.getOptions.and.resolveTo({
      options: [{ value: 'button', metadata: { appearanceProperties: 'Icon,IconDisplay,IconColor' } }],
      allowsCustomValue: false,
    });
    fixture.componentRef.setInput('block', block('set-icon-color', 'button'));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const picker = fixture.debugElement.query(By.directive(ColorPickerComponent));
    expect(picker).not.toBeNull();
    expect((picker.componentInstance as ColorPickerComponent).resetValue()).toBe(WIDGET_APPEARANCE_RESET);

    picker.triggerEventHandler('ngModelChange', '#ef4444');
    expect(updateParam.calls.mostRecent().args).toEqual(['action-1', 'color', '#ef4444']);
  });

  it('hides Set Icon Color for a widget that cannot colour an icon', async () => {
    options.getOptions.and.resolveTo({
      options: [{ value: 'slider', metadata: { appearanceProperties: 'Icon,Border,BorderColor' } }],
      allowsCustomValue: false,
    });
    fixture.componentRef.setInput('block', block('set-icon-color', 'slider'));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.debugElement.query(By.directive(ColorPickerComponent))).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('does not support this appearance setting');
  });

  const appearanceRequests = (appearances: Array<{ value: string; label: string }> | 'failed') => {
    options.getOptions.and.resolveTo({
      options: [{ value: 'button', metadata: { appearanceProperties: 'Icon,IconColor,IconAppearance' } }],
      allowsCustomValue: false,
    });
    options.loadLabeledOptions.and.resolveTo(appearances === 'failed' ? { options: [], error: 'failed' } : { options: appearances });
  };

  const appearanceBlock = (value: string) => {
    const result = block('set-icon-appearance', 'button');
    result.parameters = [...result.parameters!, {
      name: 'iconAppearance', type: 'choice', label: 'Appearance', value,
      options: [{ value: WIDGET_APPEARANCE_RESET, label: 'Automatic' }, { value: 'colorScheme=dark', label: 'Dark' }],
    }];
    return result;
  };

  const renderAppearanceBlock = async (value: string) => {
    fixture.componentRef.setInput('block', appearanceBlock(value));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture.debugElement.query(By.directive(SelectComponent));
  };

  it('offers the icon appearances the host lists, custom ones included, and writes the chosen one', async () => {
    appearanceRequests([
      { value: WIDGET_APPEARANCE_RESET, label: 'Automatic' },
      { value: 'colorScheme=dark', label: 'Dark' },
      { value: 'variant=outlined', label: 'Outlined' },
    ]);

    const select = await renderAppearanceBlock(WIDGET_APPEARANCE_RESET);

    expect(select).not.toBeNull();
    expect((select.componentInstance as SelectComponent).options.map(option => option.value))
      .toEqual([WIDGET_APPEARANCE_RESET, 'colorScheme=dark', 'variant=outlined']);
    expect(fixture.nativeElement.textContent).toContain('Appearance');

    select.triggerEventHandler('ngModelChange', 'variant=outlined');
    expect(updateParam.calls.mostRecent().args).toEqual(['action-1', 'iconAppearance', 'variant=outlined']);
  });

  it('keeps a stored custom appearance selectable after no icon offers it any more', async () => {
    appearanceRequests([{ value: WIDGET_APPEARANCE_RESET, label: 'Automatic' }]);

    const select = await renderAppearanceBlock('variant=duoTone');

    const choices = (select.componentInstance as SelectComponent).options;
    expect(choices.map(option => option.value)).toEqual(['variant=duoTone', WIDGET_APPEARANCE_RESET]);
    expect(choices[0].label).toBe('Duo tone');
  });

  it('falls back to the action parameter options when the host list cannot be loaded', async () => {
    appearanceRequests('failed');

    const select = await renderAppearanceBlock(WIDGET_APPEARANCE_RESET);

    expect((select.componentInstance as SelectComponent).options.map(option => option.value))
      .toEqual([WIDGET_APPEARANCE_RESET, 'colorScheme=dark']);
  });

  it('hides Set Icon Appearance for a widget whose icon cannot be pinned', async () => {
    options.getOptions.and.resolveTo({
      options: [{ value: 'clock', metadata: { appearanceProperties: 'BackgroundColor,Border,BorderColor' } }],
      allowsCustomValue: false,
    });
    fixture.componentRef.setInput('block', block('set-icon-appearance', 'clock'));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.debugElement.query(By.directive(SelectComponent))).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('does not support this appearance setting');
  });

  it('offers the framing controls for a widget that renders a framed icon', async () => {
    options.getOptions.and.resolveTo({
      options: [{ value: 'button', metadata: { appearanceProperties: 'Icon,IconDisplay,Border' } }],
      allowsCustomValue: false,
    });
    fixture.componentRef.setInput('block', block('set-icon-display', 'button'));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('shared-widget-icon-display-control')).not.toBeNull();
    expect(fixture.nativeElement.textContent).toContain('Unchanged');
  });

  it('hides the framing controls for a widget that renders an icon but does not frame it', async () => {
    options.getOptions.and.resolveTo({
      options: [{ value: 'slider', metadata: { appearanceProperties: 'Icon,Border,BorderColor' } }],
      allowsCustomValue: false,
    });
    fixture.componentRef.setInput('block', block('set-icon-display', 'slider'));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('shared-widget-icon-display-control')).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('does not support this appearance setting');
  });

  it('writes one parameter per framing field, named as the action declares them', async () => {
    const displayBlock = block('set-icon-display', 'button');
    displayBlock.parameters!.push(
      { name: 'iconFit', type: 'choice', label: 'Display', value: '' },
      { name: 'iconZoom', type: 'number', label: 'Zoom', value: '' },
      { name: 'iconOffsetX', type: 'number', label: 'X', value: '' },
      { name: 'iconOffsetY', type: 'number', label: 'Y', value: '' },
      { name: 'iconOpacity', type: 'number', label: 'Opacity', value: '' },
    );
    fixture.componentRef.setInput('block', displayBlock);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const control = fixture.debugElement.query(By.directive(WidgetIconDisplayControlComponent))
      .componentInstance as WidgetIconDisplayControlComponent;
    control.displayChange.emit({ fit: 'cover', offsetX: -15 });

    expect(updateParam.calls.allArgs()).toEqual([
      ['action-1', 'iconFit', 'cover'],
      ['action-1', 'iconZoom', ''],
      ['action-1', 'iconOffsetX', -15],
      ['action-1', 'iconOffsetY', ''],
      ['action-1', 'iconOpacity', ''],
    ]);
  });

  it('resets through the sentinel and leaves no value behind for the clear to discard', async () => {
    const displayBlock = block('set-icon-display', 'button');
    displayBlock.parameters!.push(
      { name: 'iconFit', type: 'choice', label: 'Display', value: 'cover' },
      { name: 'iconZoom', type: 'number', label: 'Zoom', value: 300 },
      { name: 'iconOffsetX', type: 'number', label: 'X', value: '' },
      { name: 'iconOffsetY', type: 'number', label: 'Y', value: '' },
      { name: 'iconOpacity', type: 'number', label: 'Opacity', value: '' },
    );
    fixture.componentRef.setInput('block', displayBlock);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const control = fixture.debugElement.query(By.directive(WidgetIconDisplayControlComponent))
      .componentInstance as WidgetIconDisplayControlComponent;
    control.resetRequested.emit();

    expect(updateParam.calls.allArgs()).toEqual([
      ['action-1', 'iconFit', WIDGET_APPEARANCE_RESET],
      ['action-1', 'iconZoom', ''],
      ['action-1', 'iconOffsetX', ''],
      ['action-1', 'iconOffsetY', ''],
      ['action-1', 'iconOpacity', ''],
    ]);
  });

  const iconLayerParameter = (value: string): ActionBlockParameter => ({
    name: 'iconLayer', type: 'choice', label: 'Which icon', value,
    options: [{ value: 'primary', label: 'Icon' }, { value: 'secondary', label: 'Second Icon' }],
  });

  const displayBlock = (fit: string, layer: string) => {
    const displayed = block('set-icon-display', 'button');
    displayed.parameters!.push(
      iconLayerParameter(layer),
      { name: 'iconFit', type: 'choice', label: 'Display', value: fit },
      { name: 'iconZoom', type: 'number', label: 'Zoom', value: '' },
      { name: 'iconOffsetX', type: 'number', label: 'X', value: '' },
      { name: 'iconOffsetY', type: 'number', label: 'Y', value: '' },
      { name: 'iconOpacity', type: 'number', label: 'Opacity', value: '' },
      { name: 'placement', type: 'choice', label: 'Layer', value: '', options: [
        { value: '', label: 'Unchanged' }, { value: 'front', label: 'In Front' }, { value: 'behind', label: 'Behind' },
      ] },
    );
    return displayed;
  };

  const selectOffering = (value: string): SelectComponent | undefined => fixture.debugElement
    .queryAll(By.directive(SelectComponent))
    .map(select => select.componentInstance as SelectComponent)
    .find(select => select.options.some(option => option.value === value));

  const render = async (rendered: ActionBlock) => {
    fixture.componentRef.setInput('block', rendered);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };

  it('lets an icon action pick the icon or the second icon', async () => {
    options.getOptions.and.resolveTo({
      options: [{ value: 'button', metadata: { type: 'ActionButton', appearanceProperties: 'Icon,IconDisplay,SecondaryIconDisplay' } }],
      allowsCustomValue: false,
    });
    await render(displayBlock('', 'primary'));

    const layer = selectOffering('secondary')!;
    expect(layer.options.map(option => option.value)).toEqual(['primary', 'secondary']);
    expect(selectOffering('behind')).toBeUndefined();

    fixture.debugElement.queryAll(By.directive(SelectComponent))
      .find(select => select.componentInstance === layer)!
      .triggerEventHandler('ngModelChange', 'secondary');
    expect(updateParam.calls.mostRecent().args).toEqual(['action-1', 'iconLayer', 'secondary']);
  });

  it('offers the layer of the second icon with its framing', async () => {
    await render(displayBlock('', 'secondary'));

    expect(fixture.nativeElement.querySelector('shared-widget-icon-display-control')).not.toBeNull();
    const placement = selectOffering('behind')!;
    expect(placement.options.map(option => option.value)).toEqual(['', 'front', 'behind']);

    fixture.debugElement.queryAll(By.directive(SelectComponent))
      .find(select => select.componentInstance === placement)!
      .triggerEventHandler('ngModelChange', 'behind');
    expect(updateParam.calls.mostRecent().args).toEqual(['action-1', 'placement', 'behind']);
  });

  it('resets the second icon\'s layer with its framing and hides the layer while resetting', async () => {
    await render(displayBlock('cover', 'secondary'));

    const control = fixture.debugElement.query(By.directive(WidgetIconDisplayControlComponent))
      .componentInstance as WidgetIconDisplayControlComponent;
    control.resetRequested.emit();

    expect(updateParam.calls.allArgs()).toContain(['action-1', 'iconFit', WIDGET_APPEARANCE_RESET]);
    expect(updateParam.calls.allArgs()).toContain(['action-1', 'placement', '']);

    await render(displayBlock(WIDGET_APPEARANCE_RESET, 'secondary'));
    expect(selectOffering('behind')).toBeUndefined();
  });

  it('reports the second icon as unsupported on a widget that has none', async () => {
    options.getOptions.and.resolveTo({
      options: [{ value: 'slider', metadata: { type: 'Slider', appearanceProperties: 'Icon,IconColor,Border,BorderColor' } }],
      allowsCustomValue: false,
    });
    const colored = block('set-icon-color', 'slider');
    colored.parameters!.push(iconLayerParameter('secondary'));
    await render(colored);

    expect(fixture.debugElement.query(By.directive(ColorPickerComponent))).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('does not support this appearance setting');
  });

  it('hides the icon choice on a widget type without a second icon', async () => {
    options.getOptions.and.resolveTo({
      options: [{ value: 'slider', metadata: { type: 'Slider', appearanceProperties: 'Icon,IconColor,Border,BorderColor' } }],
      allowsCustomValue: false,
    });
    const colored = block('set-icon-color', 'slider');
    colored.parameters!.push(iconLayerParameter('primary'));
    await render(colored);

    expect(selectOffering('secondary')).toBeUndefined();
    expect(fixture.debugElement.query(By.directive(ColorPickerComponent))).not.toBeNull();
  });

  const labelNumberParameter = (value: string): ActionBlockParameter => ({
    name: 'labelNumber', type: 'choice', label: 'Label to change', value,
    options: [1, 2, 3, 4].map(number => ({ value: `${number}`, label: `Label ${number}` })),
  });

  it('offers the label to change on the label actions, starting at the primary label, and writes the picked one', async () => {
    const setLabel = block('set-label');
    setLabel.parameters = [...(setLabel.parameters ?? []), labelNumberParameter('')];
    fixture.componentRef.setInput('block', setLabel);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const select = fixture.debugElement.query(By.directive(SelectComponent));
    expect((select.componentInstance as SelectComponent).options.map(option => option.label))
      .toEqual(['Label 1', 'Label 2', 'Label 3', 'Label 4']);
    expect(select.injector.get(NgModel).model).toBe('1');

    select.triggerEventHandler('ngModelChange', '3');

    expect(updateParam.calls.mostRecent().args).toEqual(['action-1', 'labelNumber', '3']);
  });

  it('hides the label to change for a widget that has only the one label, and keeps it for an Action Button', async () => {
    const render = async (type: string) => {
      options.getOptions.and.resolveTo({
        options: [{ value: 'clock', metadata: { type, appearanceProperties: 'Label,LabelColor,Font' } }],
        allowsCustomValue: false,
      });
      const setLabel = block('set-label');
      setLabel.parameters = [...(setLabel.parameters ?? []), labelNumberParameter('2')];
      fixture.componentRef.setInput('block', setLabel);
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();
      return fixture.debugElement.query(By.directive(SelectComponent));
    };

    expect(await render('Clock')).toBeNull();
    expect(await render('ActionButton')).not.toBeNull();
  });

  it('shows no label picker for an action that does not change a label', async () => {
    fixture.componentRef.setInput('block', block('set-background-color'));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.debugElement.query(By.directive(SelectComponent))).toBeNull();
  });

  it('keeps every font field explicitly unchanged until the user selects a value', async () => {
    const fontBlock = block('set-font', 'clock');
    fontBlock.parameters!.push(
      { name: 'fontFaceId', type: 'autocomplete', label: 'Font', value: '' },
      { name: 'fontSize', type: 'number', label: 'Size', value: 0 },
      { name: 'textAlign', type: 'choice', label: 'Align', value: '' },
      { name: 'labelPosition', type: 'choice', label: 'Position', value: '' },
    );
    fixture.componentRef.setInput('block', fontBlock);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('shared-widget-font-appearance-control')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('[aria-label="Leave alignment unchanged"]')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('[aria-label="Leave position unchanged"]')).not.toBeNull();
    expect(updateParam).not.toHaveBeenCalled();
  });

  it('writes a single fontFaceId parameter when a face is chosen', async () => {
    const fontBlock = block('set-font', 'clock');
    fontBlock.parameters!.push(
      { name: 'fontFaceId', type: 'autocomplete', label: 'Font', value: '' },
      { name: 'fontSize', type: 'number', label: 'Size', value: 0 },
      { name: 'textAlign', type: 'choice', label: 'Align', value: '' },
      { name: 'labelPosition', type: 'choice', label: 'Position', value: '' },
    );
    fixture.componentRef.setInput('block', fontBlock);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const control = fixture.debugElement.query(By.directive(WidgetFontAppearanceControlComponent))
      .componentInstance as WidgetFontAppearanceControlComponent;
    control.appearanceChange.emit({ field: 'fontFaceId', value: 'helvetica-neue-700-5-upright' });

    expect(updateParam).toHaveBeenCalledWith('action-1', 'fontFaceId', 'helvetica-neue-700-5-upright');
  });
});
