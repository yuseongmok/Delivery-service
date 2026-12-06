using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeliveryService.Mok.Saving
{
    [Serializable] public sealed class SaveData
    {
        public int version = 1;
        public bool challenge;
        public string scene, savedUtc, checkpoint;
        public int chapterStep, substep;
        public int prisonGrade;
        public bool restorePosition;
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity, viewRotation = Quaternion.identity;
        public int weapon = -1, ammo;
        public List<SavedFields> systems = new();
        public List<SavedStock> stock = new();
        public string pendingStock;
        public List<SavedBike> bikes = new();
        public bool[] ownedBikes;
        public int equippedBike;
        public List<SavedPizza> pizzas = new();
        public List<PizzaData> heldBoxes = new();
        public string heldIngredient;
    }
    [Serializable] public sealed class SavedFields { public string type, path; public List<SavedField> fields = new(); }
    [Serializable] public sealed class SavedField { public string name, json; }
    [Serializable] public sealed class SavedStock { public string name; public int count, pending; }
    [Serializable] public sealed class SavedBike
    {
        public string path; public Vector3 position; public Quaternion rotation;
        public float fuel, durability; public List<PizzaData> boxes = new();
    }
    [Serializable] public sealed class SavedPizza
    {
        public string owner, kind; public PizzaData data; public Vector3 position, scale;
        public Quaternion rotation; public float bakingTimer; public bool baking, finished;
        public List<PizzaData> boxes = new();
    }
}
