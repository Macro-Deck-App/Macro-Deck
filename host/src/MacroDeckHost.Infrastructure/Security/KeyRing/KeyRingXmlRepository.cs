using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace MacroDeckHost.Infrastructure.Security.KeyRing;

internal sealed class KeyRingXmlRepository : IDeletableXmlRepository
{
	private readonly IDeletableXmlRepository _inner;
	private readonly KeyRingKekHolder _holder;
	private readonly KeyRingXmlEncryptor _encryptor;

	public KeyRingXmlRepository(IDeletableXmlRepository inner, KeyRingKekHolder holder)
	{
		_inner = inner;
		_holder = holder;
		_encryptor = new KeyRingXmlEncryptor(holder);
	}

	public IReadOnlyCollection<XElement> GetAllElements()
	{
		return _inner.GetAllElements();
	}

	public void StoreElement(XElement element, string friendlyName)
	{
		// The write belongs inside the lock: a readable file that lands after the key arrived would be
		// missed by the migration that runs next.
		_holder.RunWhileKekIsFixed(() =>
			_inner.StoreElement(_holder.HasKek ? Wrap(element) : element, friendlyName));
	}

	public bool DeleteElements(Action<IReadOnlyCollection<IDeletableElement>> chooseElements)
	{
		return _inner.DeleteElements(chooseElements);
	}

	private XElement Wrap(XElement element)
	{
		var document = new XDocument(new XElement(element));
		KeyRingMigrator.Wrap(document, _encryptor);

		return document.Root!;
	}
}
