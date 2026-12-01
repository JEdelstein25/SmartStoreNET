/*
 * SmartStore tree view: <div data-sm-treeview="{options}"> rendered by Html.SmartStore().TreeView().
 * Expands and collapses nodes, loads children on demand (POST Value and Text plus the dataBinding handler's e.data;
 * the action returns a list of TreeViewItem), selects nodes and moves them with HTML5 drag and drop.
 * $(el).data('smartTreeView') keeps the members of Telerik's tTreeView that admin views use:
 * ajaxRequest() and getItemValue(li).
 */
; (function ($, window, document, undefined) {
    'use strict';

    function resolveFunction(name) {
        if (!name) return null;
        var fn = window;
        $.each(name.split('.'), function (i, part) { fn = fn ? fn[part] : null; });
        return $.isFunction(fn) ? fn : null;
    }

    function SmartTreeView(element, opts) {
        this.element = element;
        this.$element = $(element);
        this.options = opts || {};
        this.events = this.options.events || {};
        this._bind();

        // A tree without items loads its root nodes.
        if (this.options.url && !this.$element.find('.sm-treeview-item').length) {
            this.ajaxRequest();
        }
    }

    SmartTreeView.prototype = {
        raise: function (name, props) {
            var e = $.extend({ isDefaultPrevented: false }, props);
            e.preventDefault = function () { e.isDefaultPrevented = true; };
            var fn = resolveFunction(this.events[name]);
            if (fn) fn.call(this.element, e);
            this.$element.trigger($.Event(name + '.smtreeview'), [e]);
            return e;
        },

        getItemValue: function (item) {
            return $(item).closest('.sm-treeview-item').attr('data-value');
        },

        getItemText: function (item) {
            return $(item).closest('.sm-treeview-item').find('> .sm-treeview-node .sm-treeview-text').text();
        },

        // Reloads the root nodes.
        ajaxRequest: function () {
            var root = this.$element.children('.sm-treeview-group');
            if (!root.length) {
                root = $('<ul class="sm-treeview-group"></ul>').appendTo(this.$element);
            }
            return this._load(null, root);
        },

        _load: function (item, group) {
            var self = this;
            var e = this.raise('dataBinding', { item: item ? item[0] : null, data: {} });
            var data = $.extend({}, e.data);

            if (item) {
                data.Value = this.getItemValue(item);
                data.Text = this.getItemText(item);
            }

            var token = $('input[name="__RequestVerificationToken"]').first().val();
            if (token) data.__RequestVerificationToken = token;

            if (item) item.addClass('loading');

            return $.ajax({ url: this.options.url, type: 'POST', data: data, dataType: 'json', cache: false })
                .done(function (nodes) {
                    group.empty().append(self._renderItems(nodes || []).children());
                    if (item) item.removeAttr('data-load-on-demand');
                    self.raise('dataBound', { item: item ? item[0] : null });
                })
                .always(function () {
                    if (item) item.removeClass('loading');
                });
        },

        _renderItems: function (nodes) {
            var self = this;
            var ul = $('<ul class="sm-treeview-group"></ul>');

            $.each(nodes, function (i, node) {
                var children = node.Items || node.items || [];
                var loadOnDemand = node.LoadOnDemand || node.loadOnDemand;
                var hasChildren = children.length > 0 || loadOnDemand;
                var expanded = node.Expanded || node.expanded;
                var enabled = node.Enabled !== false && node.enabled !== false;
                var encoded = node.Encoded !== false && node.encoded !== false;
                var url = node.Url || node.url;
                var image = node.ImageUrl || node.imageUrl;

                var li = $('<li class="sm-treeview-item"></li>')
                    .attr('data-value', node.Value || node.value)
                    .toggleClass('collapsed', !!hasChildren && !expanded)
                    .toggleClass('expanded', !!hasChildren && !!expanded)
                    .toggleClass('disabled', !enabled);

                if (loadOnDemand && !children.length) li.attr('data-load-on-demand', 'true');

                var nodeEl = $('<div class="sm-treeview-node"></div>').appendTo(li);
                $('<span class="sm-treeview-toggle"></span>').toggleClass('invisible', !hasChildren).appendTo(nodeEl);
                if (image) $('<img class="sm-treeview-image" alt="" />').attr('src', image).appendTo(nodeEl);

                var text = $(url ? '<a class="sm-treeview-text"></a>' : '<span class="sm-treeview-text"></span>').appendTo(nodeEl);
                if (url) text.attr('href', url);
                if (encoded) text.text(node.Text || node.text || ''); else text.html(node.Text || node.text || '');

                if (children.length) li.append(self._renderItems(children));

                ul.append(li);
            });

            return ul;
        },

        toggle: function (item) {
            item = $(item);
            if (!item.is('.collapsed, .expanded')) return;

            if (item.hasClass('collapsed') && item.attr('data-load-on-demand') && this.options.url) {
                var group = item.children('.sm-treeview-group');
                if (!group.length) group = $('<ul class="sm-treeview-group"></ul>').appendTo(item);
                this._load(item, group);
            }

            item.toggleClass('collapsed expanded');
        },

        _bind: function () {
            var self = this, el = this.$element;

            el.on('click', '.sm-treeview-toggle', function (e) {
                e.preventDefault();
                self.toggle($(this).closest('.sm-treeview-item'));
            });

            el.on('click', '.sm-treeview-text', function (e) {
                var item = $(this).closest('.sm-treeview-item');
                if (item.hasClass('disabled')) return;

                var evt = self.raise('select', { item: item[0], value: self.getItemValue(item) });
                if (evt.isDefaultPrevented) {
                    e.preventDefault();
                }

                el.find('.sm-treeview-node.selected').removeClass('selected');
                item.children('.sm-treeview-node').addClass('selected');
            });

            if (!this.options.dragAndDrop) return;

            var dragged = null;

            el.on('mouseenter', '.sm-treeview-node', function () {
                $(this).attr('draggable', 'true');
            });

            el.on('dragstart', '.sm-treeview-node', function (e) {
                dragged = $(this).closest('.sm-treeview-item');
                e.originalEvent.dataTransfer.effectAllowed = 'move';
                e.originalEvent.dataTransfer.setData('text/plain', self.getItemValue(dragged) || '');
            });

            function dropPosition(node, e) {
                var rect = node.getBoundingClientRect();
                var y = e.originalEvent.clientY - rect.top;
                return y < rect.height / 4 ? 'before' : (y > rect.height * 3 / 4 ? 'after' : 'over');
            }

            el.on('dragover', '.sm-treeview-node', function (e) {
                var target = $(this).closest('.sm-treeview-item');
                if (!dragged || target[0] === dragged[0] || $.contains(dragged[0], target[0])) return;

                e.preventDefault();
                el.find('.drop-before, .drop-after, .drop-over').removeClass('drop-before drop-after drop-over');
                $(this).addClass('drop-' + dropPosition(this, e));
            });

            el.on('dragleave', '.sm-treeview-node', function () {
                $(this).removeClass('drop-before drop-after drop-over');
            });

            el.on('drop', '.sm-treeview-node', function (e) {
                e.preventDefault();
                var target = $(this).closest('.sm-treeview-item');
                var position = dropPosition(this, e);
                $(this).removeClass('drop-before drop-after drop-over');

                if (!dragged || target[0] === dragged[0] || $.contains(dragged[0], target[0])) return;

                var evt = self.raise('nodeDropped', { item: dragged[0], destinationItem: target[0], dropPosition: position });
                if (!evt.isDefaultPrevented) {
                    if (position === 'before') {
                        target.before(dragged);
                    } else if (position === 'after') {
                        target.after(dragged);
                    } else {
                        var group = target.children('.sm-treeview-group');
                        if (!group.length) group = $('<ul class="sm-treeview-group"></ul>').appendTo(target);
                        group.append(dragged);
                        target.removeClass('collapsed').addClass('expanded');
                        target.find('> .sm-treeview-node > .sm-treeview-toggle').removeClass('invisible');
                    }
                }

                dragged = null;
            });

            el.on('dragend', function () {
                dragged = null;
                el.find('.drop-before, .drop-after, .drop-over').removeClass('drop-before drop-after drop-over');
            });
        }
    };

    $.fn.smTreeView = function () {
        return this.each(function () {
            var el = $(this);
            if (!el.data('smartTreeView')) {
                el.data('smartTreeView', new SmartTreeView(this, el.data('sm-treeview')));
            }
        });
    };

    window.SmartTreeView = SmartTreeView;

    $(function () {
        $('[data-sm-treeview]').smTreeView();
    });

})(jQuery, this, document);
