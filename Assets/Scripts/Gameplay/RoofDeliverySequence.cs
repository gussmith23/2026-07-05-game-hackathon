using System.Collections;
using UnityEngine;

public class RoofDeliverySequence : MonoBehaviour
{
    public House house;
    public GameObject truck;
    public GameObject package;
    public Vector3 packageRestPosition;
    public float delayBeforeDelivery = 2f;
    public float truckTravelDuration = 3f;
    [Tooltip("After the throw the truck carries on and leaves the view at this X.")]
    public float truckExitX = 13f;
    public string stormPhase = "Storm";
    public float stormSkyBlendDuration = 8f;
    public float throwHeightOffset = 1.5f;
    public float throwSettleDuration = 1.5f;

    bool hasTriggered;

    void Awake()
    {
        house.PlayerReachedRoof += OnPlayerReachedRoof;
    }

    void OnPlayerReachedRoof(GameObject player)
    {
        // Scenes without a delivery (no truck) just leave this switched off.
        if (hasTriggered || !isActiveAndEnabled || truck == null) return;
        hasTriggered = true;
        FindAnyObjectByType<WeatherController>()?.StartStorm();
        FindAnyObjectByType<TimeOfDay>()?.BlendTo(stormPhase, stormSkyBlendDuration);
        StartCoroutine(Deliver());
    }

    IEnumerator Deliver()
    {
        yield return new WaitForSeconds(delayBeforeDelivery);

        // It left nose-first after the intro, so turn it round (off-screen) to drive back in.
        var drive = truck.GetComponent<TruckSuspension>();
        // If the player got up here very quickly the truck may still be on its way out.
        yield return StartCoroutine(drive.DriveToX(truck.transform.position.x, 0f));
        drive.TurnAround();

        yield return StartCoroutine(drive.DriveToX(packageRestPosition.x, truckTravelDuration));

        // Tossed from the truck (out on the road) across to the plane the player walks on.
        var packageThrow = package.GetComponent<PackageThrow>();
        Vector3 throwOrigin = truck.transform.position + new Vector3(0f, throwHeightOffset, 0f);
        package.SetActive(true);
        packageThrow.Throw(throwOrigin, packageRestPosition.z);

        yield return new WaitForSeconds(throwSettleDuration);

        // Carries on the way it was going and leaves on the far side.
        yield return StartCoroutine(drive.DriveToX(truckExitX, truckTravelDuration));
    }
}
