# Deprecation warning :warning:

This repository is outdated and no longer being actively maintained by the Smartstore devs. 
Users & developers are encouraged to check out the successor built on **ASP.NET Core**:
<a href="https://github.com/smartstore/Smartstore">**Smartstore 5**</a>.

<p>
	<a href="https://github.com/smartstore/Smartstore">
		<img src="assets/ready.set.go.jpg" alt="Announcing Smartstore 5">
	</a>
</p>

### System requirements

* IIS 7+
* ASP.NET 4.5+
* MS SQL Server 2008 Express (or higher) OR MS SQL Server Compact 4
* Visual C++ Redistributable für Visual Studio 2015-2019 ([Download](https://support.microsoft.com/en-us/help/2977003/the-latest-supported-visual-c-downloads))
* Full Trust



## Creating a plugin

There is no Visual Studio project template for plugins. To start a new plugin, copy the DevTools plugin in `src/Plugins/SmartStore.DevTools`, which serves as the sample plugin, then rename its project, namespaces and `Description.txt` and remove the parts you do not need.

The store is being migrated to .NET 10 and ASP.NET Core, and the DevTools plugin is not ported yet. Until it is, the sample shows the old plugin structure.



## License

Smartstore Community Edition is released under the [GPLv3 license](http://www.gnu.org/licenses/gpl-3.0.txt).
