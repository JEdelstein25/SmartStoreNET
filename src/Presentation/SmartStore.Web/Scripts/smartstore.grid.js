/*
 * SmartStore data grid: turns <div data-sm-grid="{options}"> (rendered by Html.SmartStore().Grid<T>()) into a
 * Tabulator table (Tabulator 6, MIT licence, https://tabulator.info; Content/vendors/tabulator).
 *
 * Requests:  POST page, size, sort[i][field|dir], filter[i][field|type|value] plus the dataBinding handler's e.data;
 *            bound on the server to GridCommand by GridCommandModelBinder.
 * Responses: { data: [...], total: n, aggregates: {...} } (GridModel).
 *
 * The API on $(el).data('smartGrid') keeps the members of Telerik's tGrid that admin views use:
 * currentPage, ajaxRequest(), rebind(), dataItem(rowOrElement), plus table (the Tabulator instance).
 */
; (function ($, window, document, undefined) {
    'use strict';

    // Telerik's client template syntax: <#= expr #> writes a value, <# code #> runs code.
    var templateSettings = {
        interpolate: /<#=([\s\S]+?)#>/g,
        evaluate: /<#([\s\S]+?)#>/g,
        escape: /<#:([\s\S]+?)#>/g
    };

    function resolveFunction(name) {
        if (!name) return null;
        if ($.isFunction(name)) return name;
        var fn = window;
        $.each(name.split('.'), function (i, part) {
            fn = fn ? fn[part] : null;
        });
        return $.isFunction(fn) ? fn : null;
    }

    function createEvent(props) {
        var e = $.extend({ isDefaultPrevented: false }, props);
        e.preventDefault = function () { e.isDefaultPrevented = true; };
        return e;
    }

    function escapeHtml(value) {
        return String(value)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;')
            .replace(/'/g, '&#39;');
    }

    function formatString(str) {
        var args = Array.prototype.slice.call(arguments, 1);
        return (str || '').replace(/\{(\d+)\}/g, function (m, i) {
            return typeof args[i] !== 'undefined' ? args[i] : m;
        });
    }

    function formatValue(value, col) {
        if (value === null || typeof value === 'undefined') return '';

        // Json.NET's Microsoft date format.
        var msDate = typeof value === 'string' ? /^\/Date\((-?\d+)/.exec(value) : null;
        if (msDate) {
            return new Date(parseInt(msDate[1], 10)).toLocaleString();
        }

        if (col.decimals !== null && typeof col.decimals !== 'undefined' && value !== '' && !isNaN(value)) {
            value = Number(value).toFixed(col.decimals);
        }

        return col.encoded === false ? String(value) : escapeHtml(value);
    }

    function antiforgeryToken() {
        return $('input[name="__RequestVerificationToken"]').first().val();
    }

    function SmartGrid(element, opts) {
        var self = this;

        this.element = element;
        this.$element = $(element);
        this.options = opts;
        this.texts = opts.texts || {};
        this.editing = null;
        this.currentPage = null;
        this.lastResponse = null;

        $.each(opts.columns, function (i, col) {
            if (col.template) {
                var render = _.template(col.template, templateSettings);

                // Underscore writes <#: #> through _.escape, which underscore.mixins.js replaces with a quote stripper,
                // so HTML-encode with escapeHtml while the template renders.
                col.compiledTemplate = function (data) {
                    var escape = _.escape;
                    _.escape = escapeHtml;
                    try {
                        return render(data);
                    }
                    finally {
                        _.escape = escape;
                    }
                };
            }
        });

        this._initToolbar();
        this.table = new Tabulator(this.$element.find('.sm-grid-table')[0], this._createConfig());

        this.table.on('dataProcessed', function () {
            self.raise('dataBound', { data: self.table.getData() });
            self._saveState();
        });

        this.table.on('dataLoadError', function (error) {
            self._onError(error);
        });
    }

    SmartGrid.prototype = {
        raise: function (name, props) {
            var e = createEvent(props);
            var fn = resolveFunction((this.options.events || {})[name]);
            if (fn) {
                fn.call(this.element, e);
            }
            this.$element.trigger($.Event(name + '.smgrid'), [e]);
            return e;
        },

        // Reloads the rows; goes to currentPage first if it is set (Telerik: grid.currentPage = 1; grid.ajaxRequest()).
        ajaxRequest: function () {
            var page = this.currentPage;
            this.currentPage = null;

            if (this.options.urls.select && this.options.paging) {
                return this.table.setPage(page || this.table.getPage() || 1);
            }

            return this.options.urls.select ? this.table.setData() : this.table.setData(this.options.data || []);
        },

        rebind: function () {
            this.currentPage = 1;
            return this.ajaxRequest();
        },

        // The row data of a Tabulator row, or of the row that contains a DOM element.
        dataItem: function (rowOrElement) {
            if (rowOrElement && rowOrElement.getData) {
                return rowOrElement.getData();
            }

            var rowEl = $(rowOrElement).closest('.tabulator-row')[0];
            var row = _.find(this.table.getRows(), function (r) { return r.getElement() === rowEl; });
            return row ? row.getData() : null;
        },

        _createConfig: function () {
            var self = this, opts = this.options, texts = this.texts;

            var config = {
                layout: 'fitColumns',
                index: opts.dataKeys.length ? opts.dataKeys[0].field : 'Id',
                placeholder: texts.noRecords,
                columns: _.map(opts.columns, function (col) { return self._createColumn(col); }),
                headerSortTristate: !!opts.allowUnsort,
                columnHeaderSortMulti: !!opts.multiSort,
                rowFormatter: function (row) {
                    self.raise('rowDataBound', { row: row.getElement(), dataItem: row.getData() });
                }
            };

            if (opts.initialSort) config.initialSort = opts.initialSort;
            if (opts.initialFilter) config.initialFilter = opts.initialFilter;

            if (opts.paging) {
                config.pagination = true;
                config.paginationSize = opts.pageSize;
                config.paginationInitialPage = opts.page || 1;
                config.paginationCounter = function (pageSize, currentRow, currentPage, totalRows) {
                    if (!totalRows) return '';
                    var last = Math.min(currentRow + pageSize - 1, totalRows);
                    return formatString(texts.displayingItems, currentRow, last, totalRows);
                };

                if (opts.pagerPosition === 'top') {
                    var pager = $('<div class="sm-grid-pager"></div>').insertBefore(self.$element.find('.sm-grid-table'));
                    config.paginationElement = pager[0];
                }
            }

            if (opts.urls.select) {
                config.ajaxURL = opts.urls.select;
                config.sortMode = 'remote';
                config.filterMode = 'remote';
                if (opts.paging) {
                    config.paginationMode = 'remote';
                }

                // Members of the dataBinding handler's e.data are posted with each request (search fields).
                config.ajaxParams = function () {
                    var e = self.raise('dataBinding', { data: {} });
                    return e.data || {};
                };

                config.ajaxRequestFunc = function (url, ajaxConfig, params) {
                    return self._post(url, params);
                };

                config.ajaxResponse = function (url, params, response) {
                    self.lastResponse = response || {};
                    var data = self.lastResponse.data || [];

                    if (!opts.paging) return data;

                    var total = self.lastResponse.total || 0;
                    var size = params.size || opts.pageSize || data.length || 1;
                    return { data: data, last_page: Math.max(1, Math.ceil(total / size)), last_row: total };
                };
            }
            else {
                config.data = opts.data || [];
            }

            return config;
        },

        _createColumn: function (col) {
            var self = this;
            var def = {
                title: col.title || '',
                headerSort: !!col.sortable,
                visible: col.visible !== false,
                hozAlign: col.align || undefined,
                headerHozAlign: col.headerAlign || undefined,
                cssClass: col.cssClass || undefined
            };

            if (col.field) {
                def.field = col.field;
            }

            if (col.width) {
                def.width = /^\d+(px)?$/.test(col.width) ? parseInt(col.width, 10) : col.width;
            }

            if (col.filterable && col.field) {
                def.headerFilter = col.editorValues ? 'list' : 'input';
                if (col.editorValues) {
                    def.headerFilterParams = { values: col.editorValues, clearable: true };
                }
                def.headerFilterFunc = col.dataType === 'string' || !col.dataType ? 'like' : '=';
            }

            if (col.commands) {
                def.formatter = function (cell) { return self._renderCommands(cell, col); };
            }
            else {
                def.formatter = function (cell) { return self._renderCell(cell, col); };
            }

            return def;
        },

        _isEditing: function (row) {
            return this.editing && this.editing.row === row;
        },

        _renderCell: function (cell, col) {
            var row = cell.getRow(), data = cell.getData();

            if (col.editable && this._isEditing(row)) {
                return this._renderEditor(col, data);
            }

            if (col.compiledTemplate) {
                try {
                    return col.compiledTemplate(data);
                }
                catch (ex) {
                    window.console && console.error('Grid template of column "' + (col.field || col.title) + '" failed:', ex);
                    return '';
                }
            }

            if (col.dataType === 'boolean' && col.encoded !== false) {
                return data[col.field] ? '<i class="fa fa-check text-success"></i>' : '<i class="fa fa-times text-muted"></i>';
            }

            return formatValue(cell.getValue(), col);
        },

        _renderEditor: function (col, data) {
            var draft = this.editing.draft;
            var value = col.field in draft ? draft[col.field] : data[col.field];
            var input;

            if (col.editor === 'list' && col.editorValues) {
                input = document.createElement('select');
                $.each(col.editorValues, function (val, text) {
                    var option = document.createElement('option');
                    option.value = val;
                    option.textContent = text;
                    option.selected = String(value) === val;
                    input.appendChild(option);
                });
            }
            else if (col.editor === 'tickCross') {
                input = document.createElement('input');
                input.type = 'checkbox';
                input.checked = !!value;
            }
            else {
                input = document.createElement('input');
                input.type = col.editor === 'number' ? 'number' : 'text';
                if (col.editor === 'number') input.step = 'any';
                input.value = value === null || typeof value === 'undefined' ? '' : value;
            }

            input.className = input.type === 'checkbox' ? 'sm-grid-editor' : 'form-control form-control-sm sm-grid-editor';
            input.name = col.field;

            $(input).on('change input', function () {
                draft[col.field] = input.type === 'checkbox' ? input.checked : input.value;
            }).on('click', function (e) {
                e.stopPropagation();
            });

            return input;
        },

        _renderCommands: function (cell, col) {
            var self = this, row = cell.getRow();
            var holder = document.createElement('div');
            holder.className = 'sm-grid-commands';

            function button(cssClass, text, handler, attrs, bubble) {
                var btn = $('<button type="button" class="btn btn-sm"></button>')
                    .addClass(cssClass)
                    .text(text || '')
                    .on('click', function (e) {
                        e.preventDefault();
                        if (!bubble) {
                            e.stopPropagation();
                        }
                        handler();
                    });
                if (attrs) btn.attr(attrs);
                holder.appendChild(btn[0]);
            }

            if (this._isEditing(row)) {
                var edit = _.findWhere(col.commands, { name: 'edit' }) || {};
                button('btn-primary sm-grid-update', this.editing.isNew ? (edit.insertText || this.texts.insert) : (edit.updateText || this.texts.update), function () { self.save(); });
                button('btn-secondary sm-grid-cancel', edit.cancelText || this.texts.cancel, function () { self.cancel(); });
                return holder;
            }

            $.each(col.commands, function (i, cmd) {
                if (cmd.name === 'edit') {
                    button('btn-secondary sm-grid-edit', cmd.text || self.texts.edit, function () { self.edit(row); }, cmd.attrs);
                }
                else if (cmd.name === 'delete') {
                    button('btn-danger sm-grid-delete', cmd.text || self.texts['delete'], function () { self.remove(row); }, cmd.attrs);
                }
                else {
                    // Custom command: the button has the class grid-cmd-{name} and raises the command event.
                    // Its click bubbles, as with Telerik, to the views' delegated handlers: $(grid).on('click', '.grid-cmd-{name}', ...).
                    button('btn-secondary grid-cmd-' + cmd.name, cmd.text || cmd.name, function () {
                        self.raise('command', { name: cmd.name, dataItem: row.getData(), row: row.getElement() });
                    }, cmd.attrs, true);
                }
            });

            return holder;
        },

        edit: function (row) {
            if (this.editing) this.cancel();

            this.editing = { row: row, draft: {}, isNew: false };
            row.reformat();
            this.raise('edit', { mode: 'edit', row: row.getElement(), dataItem: row.getData() });
        },

        insert: function () {
            var self = this;
            if (this.editing) this.cancel();

            return this.table.addRow({}, true).then(function (row) {
                self.editing = { row: row, draft: {}, isNew: true };
                row.reformat();
                self.raise('edit', { mode: 'insert', row: row.getElement(), dataItem: {} });
            });
        },

        cancel: function () {
            var editing = this.editing;
            if (!editing) return;

            this.editing = null;
            if (editing.isNew) {
                editing.row.delete();
            }
            else {
                editing.row.reformat();
            }
        },

        save: function () {
            var self = this, opts = this.options, editing = this.editing;
            if (!editing) return;

            var data = editing.row.getData();
            var values = {};

            // Post the key and the editable fields, as Telerik's inline editing did.
            $.each(opts.columns, function (i, col) {
                if (col.editable) {
                    values[col.field] = col.field in editing.draft ? editing.draft[col.field] : data[col.field];
                }
            });

            if (!editing.isNew) {
                $.each(opts.dataKeys, function (i, key) {
                    values[key.field] = data[key.field];
                    values[key.routeKey] = data[key.field];
                });
            }

            var e = this.raise('save', { mode: editing.isNew ? 'insert' : 'edit', values: values, dataItem: data, row: editing.row.getElement() });
            if (e.isDefaultPrevented) return;

            var url = editing.isNew ? opts.urls.insert : opts.urls.update;
            if (!url) {
                // Without a URL the change stays on the client.
                this.editing = null;
                editing.row.update(values);
                editing.row.reformat();
                return;
            }

            return this._post(url, e.values).then(function () {
                self.editing = null;
                return self.ajaxRequest();
            }, function () { });
        },

        remove: function (row) {
            var self = this, opts = this.options;
            var data = row.getData();

            if (opts.confirmDelete && !window.confirm(this.texts.deleteConfirmation)) return;

            var e = this.raise('delete', { dataItem: data, row: row.getElement() });
            if (e.isDefaultPrevented) return;

            if (!opts.urls['delete']) {
                row.delete();
                return;
            }

            // Every data key under its route key, as Telerik posted them.
            var values = {};
            if (opts.dataKeys.length) {
                $.each(opts.dataKeys, function (i, key) {
                    values[key.routeKey] = data[key.field];
                });
            }
            else {
                values.id = data.Id;
            }

            return this._post(opts.urls['delete'], values).then(function () {
                return self.ajaxRequest();
            }, function () { });
        },

        _post: function (url, params) {
            var self = this;
            var data = $.extend({}, params);
            var token = antiforgeryToken();
            if (token) data.__RequestVerificationToken = token;

            // Numbers post invariant ("1234.5"); "__Invariant" tells model binding not to read them with the working culture.
            var columns = this.options.columns;
            var invariant = _.filter(_.keys(data), function (key) {
                var col = _.findWhere(columns, { field: key });
                return typeof data[key] === 'number' || (col && col.editor === 'number');
            });
            var body = $.param(data) + (invariant.length ? '&' + $.param({ __Invariant: invariant }, true) : '');

            return new Promise(function (resolve, reject) {
                $.ajax({ url: url, type: 'POST', data: body, dataType: 'json', cache: false, global: false })
                    .done(function (response) { resolve(response); })
                    .fail(function (xhr) {
                        self._onError(xhr);
                        reject(xhr);
                    });
            });
        },

        _onError: function (xhr) {
            if (!xhr || typeof xhr.status === 'undefined' || xhr._smGridHandled) return;
            xhr._smGridHandled = true;

            var e = this.raise('error', { XMLHttpRequest: xhr });
            if (e.isDefaultPrevented) return;

            var message = xhr.responseText || xhr.statusText || 'Error';
            if (/^\s*</.test(message)) message = xhr.statusText || 'Error';

            if ($.isFunction(window.displayNotification)) {
                window.displayNotification(message, 'error');
            }
            else {
                window.alert(message);
            }
        },

        _initToolbar: function () {
            var self = this, insert = this.options.insert;
            if (!insert) return;

            var toolbar = this.$element.find('.sm-grid-toolbar');
            if (!toolbar.length) {
                toolbar = $('<div class="sm-grid-toolbar"></div>').prependTo(this.$element);
            }

            $('<button type="button" class="btn btn-primary btn-sm sm-grid-insert"><i class="fa fa-plus"></i> <span></span></button>')
                .attr(insert.attrs || {})
                .find('span').text(insert.text).end()
                .on('click', function (e) {
                    e.preventDefault();
                    self.insert();
                })
                .appendTo(toolbar);
        },

        // PreserveGridState: posts the state to Admin's CommonController.SetGridState after each load.
        _saveState: function () {
            var state = this.options.state;
            if (!state || !state.href) return;

            var table = this.table;
            $.ajax({
                type: 'POST',
                url: state.href,
                global: false,
                data: {
                    gridId: state.key,
                    path: location.pathname + location.search,
                    page: this.options.paging ? table.getPage() : 1,
                    size: this.options.paging ? table.getPageSize() : 0,
                    orderBy: _.map(table.getSorters(), function (s) { return s.field + '-' + s.dir; }).join('~'),
                    filter: _.map(table.getFilters(true), function (f) { return f.field + '~' + f.type + '~' + f.value; }).join('~and~'),
                    __RequestVerificationToken: antiforgeryToken()
                }
            });
        }
    };

    $.fn.smGrid = function () {
        return this.each(function () {
            var el = $(this);
            if (!el.data('smartGrid')) {
                el.data('smartGrid', new SmartGrid(this, el.data('sm-grid')));
            }
        });
    };

    window.SmartGrid = SmartGrid;

    $(function () {
        $('[data-sm-grid]').smGrid();
    });

})(jQuery, this, document);
