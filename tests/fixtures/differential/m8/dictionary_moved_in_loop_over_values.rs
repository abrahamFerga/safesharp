#![allow(unused, non_snake_case)]
use std::collections::HashMap;
fn main() {
    let mut map = HashMap::new();
    map.insert(1, 2);
    for value in map.values() {
        let other = map;
        break;
    }
}
