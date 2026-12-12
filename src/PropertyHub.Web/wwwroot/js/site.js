const kind = document.querySelector("[data-listing-kind]");
const status = document.querySelector("[data-listing-status]");
const priceLabel = document.querySelector("[data-price-label]");

if (kind && status && priceLabel) {
    const updateListingType = () => {
        const renting = kind.value === "Rent";
        const invalidStatus = renting ? "Sold" : "Rented";

        for (const option of status.options) {
            option.disabled = option.value === invalidStatus;
        }

        if (status.value === invalidStatus) {
            status.value = "Available";
        }

        priceLabel.textContent = renting ? "Monthly rent in GBP" : "Sale price in GBP";
        for (const group of document.querySelectorAll("[data-kind-fields]")) {
            group.hidden = group.dataset.kindFields !== kind.value;
        }
    };

    kind.addEventListener("change", updateListingType);
    updateListingType();
}
