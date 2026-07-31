import sys

def trace_depth(filename, target_line):
    with open(filename, 'r', encoding='utf-8') as f:
        lines = f.readlines()

    stack = []
    
    for line_num, line in enumerate(lines, 1):
        if line_num > target_line:
            break
            
        clean_line = line.split('//')[0]
        for char_pos, char in enumerate(clean_line):
            if char == '{':
                stack.append(line_num)
            elif char == '}':
                if len(stack) > 0:
                    stack.pop()

    print(f"At line {target_line}, stack depth is {len(stack)}")
    print("Unclosed blocks opened at lines:")
    for loc in stack:
        print(f"  Line {loc}: {lines[loc-2].strip() if loc > 1 else ''} -> {lines[loc-1].strip()}")

if __name__ == '__main__':
    trace_depth(sys.argv[1], int(sys.argv[2]))
