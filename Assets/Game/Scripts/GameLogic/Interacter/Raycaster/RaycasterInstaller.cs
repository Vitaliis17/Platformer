using UnityEngine;
using UnityEngine.InputSystem;
using Zenject;

public class RaycasterInstaller : MonoInstaller
{
    [SerializeField] private LayerMask _inventoryContainerLayer;
    [SerializeField] private LayerMask _interactableLayer;
    [SerializeField] private LayerMask _cableSourceLayer;
    [SerializeField] private LayerMask _cableSocketLayer;

    public override void InstallBindings()
    {
        Container.BindInterfacesTo<RaycastPresenter>().AsSingle();

        Container.Bind<IInteractionTargetSelector>().To<InteractionTargetSelector>().AsSingle();

        Container.Bind<IPointerInteraction>().To<PointerInteraction>().AsSingle();
        Container.Bind<IHoldBehaviour>().To<ItemHoldBehaviour>().AsSingle();
        Container.Bind<ISpecialHoldBehaviour>().To<CableHoldBehaviour>().AsSingle();

        Container.Bind<IRaycaster<IPointerInteractable>>().To<Raycaster<IPointerInteractable>>()
            .AsSingle().WithArguments(_interactableLayer);

        Container.Bind<IRaycaster<IInventoryContainer>>().FromInstance(new TargetRaycaster<IInventoryContainer>(_inventoryContainerLayer));
        Container.Bind<IRaycaster<ICableSource>>().FromInstance(new TargetRaycaster<ICableSource>(_cableSourceLayer));
        Container.Bind<IRaycaster<ICableSocket>>().FromInstance(new TargetRaycaster<ICableSocket>(_cableSocketLayer));

        Container.Bind<IRaycastPointer>().To<RaycastPointer>().AsSingle();
    }

    private sealed class TargetRaycaster<T> : IRaycaster<T> where T : class
    {
        private readonly LayerMask _layers;

        [Inject]
        public TargetRaycaster(LayerMask layers)
            => _layers = layers;

        public T Raycast()
        {
            if (_layers.value == 0 || Pointer.current == null)
                return null;

            Camera camera = Camera.main;

            if (camera == null)
                return null;

            Ray ray = camera.ScreenPointToRay(Pointer.current.position.ReadValue());

            foreach (RaycastHit2D hit in Physics2D.GetRayIntersectionAll(ray, Mathf.Infinity, _layers))
            {
                if (hit.collider.TryGetComponent(out T target))
                    return target;
            }

            return null;
        }
    }
}
